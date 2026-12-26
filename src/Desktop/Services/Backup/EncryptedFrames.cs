using System;
using System.Text;
using System.Linq;
using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;

namespace Switcher
{
    // Fixed maximum sizes are enforced before allocation and decompression.
    internal sealed class EncryptedFrames : IDisposable
    {
        const int Limit=1048576;
        static readonly byte[] Magic=Encoding.ASCII.GetBytes("TYMRA-01");
        readonly byte[] state=new byte[64];
        readonly Stream stream;
        internal EncryptedFrames(Stream file,string password,bool write)
        {
            stream=file;
            if(write) stream.Write(Magic,0,Magic.Length);
            else if(!Magic.SequenceEqual(ReadBytes(Magic.Length))) throw new InvalidDataException("Unsupported backup.");
            var salt=write?Sodium.Random(16):ReadBytes(16);
            var header=write?new byte[24]:ReadBytes(24);
            var key=Sodium.Key(password,salt);
            try
            {
                if((write ? Sodium.Writer : Sodium.Reader)(state,header,key)!=0) throw Invalid();
                if(write)
                {
                    file.Write(salt,0,salt.Length);
                    file.Write(header,0,header.Length);
                }
            }
            finally { Array.Clear(key,0,key.Length); }
        }
        static InvalidDataException Invalid()
        {
            return new InvalidDataException("Incorrect password or damaged backup.");
        }
        byte[] ReadBytes(int length)
        {
            var result=new byte[length];
            int offset=0;
            while(offset<length)
            {
                int n=stream.Read(result,offset,length-offset);
                if(n<=0) throw Invalid();
                offset+=n;
            }
            return result;
        }
        internal void Write(byte[] data,bool final=false)
        {
            if(data.Length>Limit) throw new InvalidDataException("Backup record too large.");
            var cipher=new byte[data.Length+17];
            long size;
            if(Sodium.Seal(state,cipher,out size,data,data.Length,IntPtr.Zero,0,(byte)(final?3:0))!=0 ||
                size!=cipher.Length) throw Invalid();
            stream.Write(BitConverter.GetBytes(cipher.Length),0,4);
            stream.Write(cipher,0,cipher.Length);
        }
        internal byte[] Read(bool final=false)
        {
            int length=BitConverter.ToInt32(ReadBytes(4),0);
            if(length<17 || length>Limit+17) throw Invalid();
            var cipher=ReadBytes(length);
            var plain=new byte[length-17];
            long size;
            byte tag;
            if(Sodium.Open(state,plain,out size,out tag,cipher,length,IntPtr.Zero,0)!=0 ||
                size!=plain.Length || tag!=(final?3:0) || final && stream.ReadByte()!=-1) throw Invalid();
            return plain;
        }

        internal void WriteFile(Stream input,System.Threading.CancellationToken token)
        {
            const int block=262144;
            Write(BitConverter.GetBytes(input.Length));
            long remaining=input.Length;
            var bytes=new byte[block];
            while(remaining>0)
            {
                token.ThrowIfCancellationRequested();
                int count=input.Read(bytes,0,(int)Math.Min(block,remaining));
                if(count==0) throw new EndOfStreamException();
                using(var compressed=new MemoryStream())
                {
                    using(var zip=new DeflateStream(compressed,CompressionLevel.Fastest,true)) zip.Write(bytes,0,count);
                    Write(compressed.ToArray());
                }
                remaining-=count;
            }
            Array.Clear(bytes,0,bytes.Length);
        }

        internal long ReadFile(Stream output,long maximum,System.Threading.CancellationToken token)
        {
            var size=Read();
            if(size.Length!=8) throw Invalid();
            long length=BitConverter.ToInt64(size,0);
            if(length<0 || length>maximum) throw new InvalidDataException("Backup exceeds its permitted size.");
            long remaining=length;
            var buffer=new byte[65536];
            while(remaining>0)
            {
                token.ThrowIfCancellationRequested();
                using(var zip=new DeflateStream(new MemoryStream(Read()),CompressionMode.Decompress))
                {
                    int count,total=0;
                    while((count=zip.Read(buffer,0,buffer.Length))>0)
                    {
                        remaining-=count;
                        total+=count;
                        if(remaining<0 || total>262144) throw Invalid();
                        output.Write(buffer,0,count);
                    }
                    if(total==0) throw Invalid();
                }
            }
            Array.Clear(buffer,0,buffer.Length);
            return length;
        }
        public void Dispose() { Array.Clear(state,0,state.Length); }
    }
}
