using System.Runtime.InteropServices;

namespace Mind8Kernel
{
    /// <summary>MCode�̈�A�N�Z�X�|�C���^</summary>
    public class MCodePointer{
        private const uint HeapAddressBase = 0x20000000;
        private const uint HeapAddressLimit = 0x3FFFFFFF;
        private readonly uint mcodeSize=2;
        private readonly uint mcodeSizeDouble=4;
        private uint mcodeIndex;
        private byte[] mcodeArray =[];
        internal StackPointer? ExecutionReturnStack { get; set; }
        private uint nextHeapAddress = HeapAddressBase;
        private readonly SortedDictionary<uint, byte[]> heapBlocks = [];
        private readonly List<(uint Address, int Length)> freeHeapBlocks = [];
        private readonly SortedDictionary<uint, (IntPtr Pointer, int Length)> mappedViews = [];
        public void SetupMcodeArray(byte[] McodeBase){
            if (mappedViews.Count != 0)
                throw new InvalidOperationException("Mapped views must be unmapped before replacing M-code.");
            mcodeArray=McodeBase;
            nextHeapAddress = HeapAddressBase;
            heapBlocks.Clear();
            freeHeapBlocks.Clear();
        }
        public void ResetMcodeIndex(uint index){
            mcodeIndex=index;;
        }
        public void MoveMcodeIndexByByte(int point){
            mcodeIndex=(uint)(mcodeIndex + point);//byte�z��C���f�b�N�X�P�ʂňړ�
        }
        public void MoveMcodeIndex(int point){
            mcodeIndex=(uint)(mcodeIndex + point*mcodeSize);//byte�z��C���f�b�N�X=�A�h���X�|�C���^�ϐ��̒l*2
        }
        public uint GetMcodeIndex(){
            return mcodeIndex;
        }
        public uint AppendBytes(ReadOnlySpan<byte> bytes){
            int index = mcodeArray.Length;
            int newLength = checked(index + bytes.Length);
            if (newLength > HeapAddressBase)
                throw new OutOfMemoryException("The M-code region overlaps the virtual heap address range.");
            Array.Resize(ref mcodeArray, newLength);
            bytes.CopyTo(mcodeArray.AsSpan(index));
            return (uint)index;
        }
        public uint AllocateBytes(uint count)
        {
            int length = checked((int)Math.Max(count, 1));
            byte[] newBlock = new byte[length];
            uint address = ReserveHeapAddress(length);
            heapBlocks.Add(address, newBlock);
            return address;
        }

        private uint ReserveHeapAddress(int length)
        {
            int freeIndex = freeHeapBlocks.FindIndex(freeBlock => freeBlock.Length >= length);
            uint address;
            if (freeIndex >= 0)
            {
                address = freeHeapBlocks[freeIndex].Address;
                freeHeapBlocks.RemoveAt(freeIndex);
            }
            else
            {
                uint alignedAddress = checked((nextHeapAddress + 3) & ~3u);
                uint nextAddress = checked(alignedAddress + (uint)length);
                if (nextAddress > HeapAddressLimit || mcodeArray.Length > HeapAddressBase)
                    throw new OutOfMemoryException("The virtual M-code heap address range is exhausted.");
                address = alignedAddress;
                nextHeapAddress = nextAddress;
            }

            return address;
        }

        internal uint RegisterMappedView(IntPtr pointer, uint length)
        {
            if (pointer == IntPtr.Zero || length == 0)
                throw new ArgumentOutOfRangeException(nameof(length), "A mapped view must have a nonzero address and length.");
            int size = checked((int)length);
            uint address = ReserveHeapAddress(size);
            mappedViews.Add(address, (pointer, size));
            return address;
        }

        internal bool TryGetMappedView(uint address, out IntPtr pointer)
        {
            if (mappedViews.TryGetValue(address, out var view))
            {
                pointer = view.Pointer;
                return true;
            }
            pointer = IntPtr.Zero;
            return false;
        }

        internal void RemoveMappedView(uint address)
        {
            if (!mappedViews.Remove(address, out var view))
                throw new ArgumentOutOfRangeException(nameof(address), "The address is not a mapped view.");
            freeHeapBlocks.Add((address, view.Length));
        }

        internal IEnumerable<uint> MappedViewAddresses => mappedViews.Keys.ToArray();

        private bool TryGetMappedRange(uint index, uint count, out IntPtr pointer)
        {
            foreach (var entry in mappedViews.Reverse())
            {
                if (entry.Key > index) continue;
                uint offset = index - entry.Key;
                uint length = (uint)entry.Value.Length;
                if (offset <= length && count <= length - offset)
                {
                    pointer = IntPtr.Add(entry.Value.Pointer, checked((int)offset));
                    return true;
                }
                break;
            }
            pointer = IntPtr.Zero;
            return false;
        }

        public void FreeBytes(uint address)
        {
            if (address == 0) return;
            if (!heapBlocks.Remove(address, out byte[]? block))
                throw new ArgumentOutOfRangeException(nameof(address), "The address is not an active M-code heap allocation.");
            Array.Clear(block);
            freeHeapBlocks.Add((address, block.Length));
        }

        public ushort ReadMcode(){
            byte[] int16Byte = ReadInstructionBytes(2);
            return BitConverter.ToUInt16(int16Byte, 0);
        }
         public short ReadMcodeShort(){  /* FETCH_MCODE_SHORT */
            byte[] int16Byte = ReadInstructionBytes(2);
            return BitConverter.ToInt16(int16Byte, 0);
        }       
        public ushort FetchMcode(){ /* FETCH_MCODE */
            byte[] int16Byte = ReadInstructionBytes(2);
            mcodeIndex +=2;
            return BitConverter.ToUInt16(int16Byte, 0);
        }
        public uint FetchMcodeInt(){ /* FETCH_MCODE_LONG */
            byte[] int32Byte = ReadInstructionBytes(4);
            mcodeIndex +=mcodeSizeDouble;
            return BitConverter.ToUInt32(int32Byte, 0);
        }
        public ushort GetMCodeCurrentIndex(){/* for unsigned short access  */
            return FetchMcode();
        }
        private byte[] ReadInstructionBytes(uint count)
        {
            if ((mcodeIndex & 0xC0000000) == 0xC0000000)
            {
                if (ExecutionReturnStack is null)
                    throw new InvalidOperationException("Return-stack execution is not configured.");
                return ExecutionReturnStack.GetBytes(mcodeIndex & 0x3FFFFFFF, count);
            }
            return GetUb(mcodeIndex, count);
        }
        public byte[] GetUb(uint index,uint count){
            if (index >= HeapAddressBase)
            {
                if (TryGetMappedRange(index, count, out IntPtr pointer))
                {
                    byte[] mapped = new byte[checked((int)count)];
                    Marshal.Copy(pointer, mapped, 0, mapped.Length);
                    return mapped;
                }
                (byte[] block, int offset) = GetHeapBlock(index, count);
                return block.AsSpan(offset, checked((int)count)).ToArray();
            }
            if (index > mcodeArray.Length || count > mcodeArray.Length - index)
            {
                throw new ArgumentOutOfRangeException(nameof(index), "Requested M-code byte range is outside the loaded data.");
            }

            byte[] chars = new byte[count];
            for (uint i = 0; i < count; i++) chars[i] = mcodeArray[index + i];
            return chars;
        }
        public void ClearBytes(uint index, uint count){
            if (index >= HeapAddressBase)
            {
                if (TryGetMappedRange(index, count, out IntPtr pointer))
                {
                    byte[] zeroes = new byte[Math.Min(checked((int)count), 4096)];
                    for (uint cursor = 0; cursor < count;)
                    {
                        int size = (int)Math.Min((uint)zeroes.Length, count - cursor);
                        Marshal.Copy(zeroes, 0, IntPtr.Add(pointer, (int)cursor), size);
                        cursor += (uint)size;
                    }
                    return;
                }
                (byte[] block, int offset) = GetHeapBlock(index, count);
                block.AsSpan(offset, checked((int)count)).Clear();
                return;
            }
            if (index > mcodeArray.Length || count > mcodeArray.Length - index)
                throw new ArgumentOutOfRangeException(nameof(index), "Requested M-code byte range is outside the loaded data.");
            mcodeArray.AsSpan(checked((int)index), checked((int)count)).Clear();
        }
        public void WriteBytes(uint index, ReadOnlySpan<byte> bytes){
            if (index >= HeapAddressBase)
            {
                if (TryGetMappedRange(index, checked((uint)bytes.Length), out IntPtr pointer))
                {
                    byte[] copy = bytes.ToArray();
                    Marshal.Copy(copy, 0, pointer, copy.Length);
                    return;
                }
                (byte[] block, int offset) = GetHeapBlock(index, checked((uint)bytes.Length));
                bytes.CopyTo(block.AsSpan(offset));
                return;
            }
            if (index > mcodeArray.Length || bytes.Length > mcodeArray.Length - index)
                throw new ArgumentOutOfRangeException(nameof(index), "Requested M-code byte range is outside the loaded data.");
            bytes.CopyTo(mcodeArray.AsSpan(checked((int)index)));
        }
        private (byte[] Block, int Offset) GetHeapBlock(uint index, uint count)
        {
            foreach (KeyValuePair<uint, byte[]> entry in heapBlocks.Reverse())
            {
                if (entry.Key > index) continue;
                uint offset = index - entry.Key;
                uint blockLength = checked((uint)entry.Value.Length);
                if (offset <= blockLength && count <= blockLength - offset)
                    return (entry.Value, checked((int)offset));
                break;
            }

            throw new ArgumentOutOfRangeException(nameof(index), "Requested heap byte range is outside an active allocation.");
        }

        public uint SearchByteDirectForward(uint index, uint count, byte target){
            for (uint position = 0; position < count; position++)
            {
                uint currentIndex = checked(index + position);
                if (currentIndex >= HeapAddressBase)
                {
                    if (GetUb(currentIndex, 1)[0] == target)
                        return position + 1;
                    continue;
                }
                if (currentIndex >= mcodeArray.Length)
                {
                    throw new ArgumentOutOfRangeException(nameof(count), "Requested M-code search exceeds the loaded data.");
                }

                if (mcodeArray[currentIndex] == target)
                {
                    return position + 1;
                }
            }

            return 0;
        }
        public short GetSs(){/* for signed short access  */
            return unchecked((short)FetchMcode());
        }
        public int GetSl(){/* for signed long access   */
            return unchecked((int)FetchMcodeInt());
        }
        public uint GetUl(){/* for unsigned long access   */
            return FetchMcodeInt();
        }
        public long GetSll(){/* for signed long long access   */
            byte[] int64Byte = ReadInstructionBytes(8);
            mcodeIndex +=8;
            return BitConverter.ToInt64(int64Byte, 0);
        }
        public ulong GetUll(){/* for unsigned long long access   */
            byte[] int64Byte = ReadInstructionBytes(8);
            mcodeIndex +=8;
            return BitConverter.ToUInt64(int64Byte, 0);
        }
    }
}