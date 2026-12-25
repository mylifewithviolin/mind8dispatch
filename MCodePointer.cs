    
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
        private uint nextHeapAddress = HeapAddressBase;
        private readonly SortedDictionary<uint, byte[]> heapBlocks = [];
        private readonly List<(uint Address, int Length)> freeHeapBlocks = [];
        public void SetupMcodeArray(byte[] McodeBase){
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

            heapBlocks.Add(address, newBlock);
            return address;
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
            byte[] int16Byte = new byte[mcodeSize];
            for (ulong i = 0; i < mcodeSize; i++) int16Byte[i] = mcodeArray[mcodeIndex + i];
            return BitConverter.ToUInt16(int16Byte, 0);
        }
         public short ReadMcodeShort(){  /* FETCH_MCODE_SHORT */
            byte[] int16Byte = new byte[mcodeSize];
            for (ulong i = 0; i < mcodeSize; i++) int16Byte[i] = mcodeArray[mcodeIndex + i];
            return BitConverter.ToInt16(int16Byte, 0);
        }       
        public ushort FetchMcode(){ /* FETCH_MCODE */
            byte[] int16Byte = new byte[mcodeSize];
            for (ulong i = 0; i < mcodeSize; i++) int16Byte[i] = mcodeArray[mcodeIndex + i];
            mcodeIndex +=2;
            return BitConverter.ToUInt16(int16Byte, 0);
        }
        public uint FetchMcodeInt(){ /* FETCH_MCODE_LONG */
            byte[] int32Byte = new byte[mcodeSizeDouble];
            for (ulong i = 0; i < mcodeSizeDouble; i++) int32Byte[i] = mcodeArray[mcodeIndex + i];
            mcodeIndex +=mcodeSizeDouble;
            return BitConverter.ToUInt32(int32Byte, 0);
        }
        public ushort GetMCodeCurrentIndex(){/* for unsigned short access  */
            byte[] int16Byte = new byte[mcodeSize];
            for (ulong i = 0; i < mcodeSize; i++) int16Byte[i] = mcodeArray[mcodeIndex + i];
            mcodeIndex +=2;
            return BitConverter.ToUInt16(int16Byte, 0);
        }
        public byte[] GetUb(uint index,uint count){
            if (index >= HeapAddressBase)
            {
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
            byte[] int16Byte = new byte[mcodeSize];
            for (ulong i = 0; i < mcodeSize; i++) int16Byte[i] = mcodeArray[mcodeIndex + i];
            mcodeIndex +=2;
            return BitConverter.ToInt16(int16Byte, 0);
        }
        public int GetSl(){/* for signed long access   */
            byte[] int32Byte = new byte[4];
            for (ulong i = 0; i < 4; i++) int32Byte[i] = mcodeArray[mcodeIndex + i];
            mcodeIndex +=4;
            return BitConverter.ToInt32(int32Byte, 0);
        }
        public uint GetUl(){/* for unsigned long access   */
            return FetchMcodeInt();
        }
        public long GetSll(){/* for signed long long access   */
            byte[] int64Byte = new byte[8];
            for (ulong i = 0; i < 8; i++) int64Byte[i] = mcodeArray[mcodeIndex + i];
            mcodeIndex +=8;
            return BitConverter.ToInt64(int64Byte, 0);
        }
        public ulong GetUll(){/* for unsigned long long access   */
            byte[] int64Byte = new byte[8];
            for (ulong i = 0; i < 8; i++) int64Byte[i] = mcodeArray[mcodeIndex + i];
            mcodeIndex +=8;
            return BitConverter.ToUInt64(int64Byte, 0);
        }
    }
}