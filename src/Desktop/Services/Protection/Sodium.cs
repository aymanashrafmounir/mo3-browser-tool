using System;
using System.IO;
using System.Text;
using System.Security.Cryptography;
using System.Runtime.InteropServices;

namespace Switcher
{
    internal static class Sodium
    {
        const string Digest="96D67B19CE1D28857FEFF5B58F59B817FFDCA723D95D7338B39B765510E06DE6";
        [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
        static extern IntPtr LoadLibraryEx(string name,IntPtr reserved,int flags);
        [DllImport("kernel32.dll",ExactSpelling=true)]
        static extern IntPtr GetProcAddress(IntPtr module,string name);
        static readonly IntPtr module;
        delegate int Initialize();
        delegate int HashPin(byte[] hash,byte[] pin,long length,long cost,long memory,int algorithm);
        delegate int CheckPin(byte[] hash,byte[] pin,long length);
        delegate int Derive(byte[] key,long size,byte[] password,long length,byte[] salt,long cost,long memory,int algorithm);
        internal delegate int Start(byte[] state,byte[] header,byte[] key);
        internal delegate int Push(byte[] state,byte[] cipher,out long size,byte[] data,long count,IntPtr aad,long extra,byte tag);
        internal delegate int Pull(byte[] state,byte[] data,out long size,out byte tag,byte[] cipher,long count,IntPtr aad,long extra);
        internal static readonly Start Writer,Reader;
        internal static readonly Push Seal;
        internal static readonly Pull Open;

        static T Function<T>(string name) where T:class
        {
            var p=GetProcAddress(module,name);
            if(p==IntPtr.Zero) throw new CryptographicException("Missing encryption function.");
            return (T)(object)Marshal.GetDelegateForFunctionPointer(p,typeof(T));
        }

        static Sodium()
        {
            string root=Path.Combine(Path.GetTempPath(),"Tymra-"+Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            SafeTree.Check(root);
            string path=Path.Combine(root,"libsodium.dll");
            using(var source=typeof(Sodium).Assembly.GetManifestResourceStream("Tymra.Sodium"))
            using(var file=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None))
                source.CopyTo(file);
            using(var file=File.OpenRead(path))
            using(var hash=SHA256.Create())
            {
                if(BitConverter.ToString(hash.ComputeHash(file)).Replace("-","")!=Digest)
                    throw new CryptographicException("Unexpected encryption library.");
                module=LoadLibraryEx(path,IntPtr.Zero,0x800);
                if(module==IntPtr.Zero || Function<Initialize>("sodium_init")()<0)
                    throw new CryptographicException("Encryption unavailable on this computer.");
            }
            AppDomain.CurrentDomain.ProcessExit += delegate
            {
                try { FreeLibrary(module); File.Delete(path); Directory.Delete(root); } catch { }
            };
            const string prefix="crypto_secretstream_xchacha20poly1305_";
            Writer=Function<Start>(prefix+"init_push");
            Reader=Function<Start>(prefix+"init_pull");
            Seal=Function<Push>(prefix+"push");
            Open=Function<Pull>(prefix+"pull");
        }

        [DllImport("kernel32.dll")]
        static extern bool FreeLibrary(IntPtr h);
        internal static byte[] Random(int length)
        {
            var result=new byte[length];
            using(var rng=RandomNumberGenerator.Create()) rng.GetBytes(result);
            return result;
        }

        internal static byte[] Key(string password,byte[] salt)
        {
            if(salt.Length!=16 || string.IsNullOrEmpty(password)) throw new CryptographicException("Enter a password.");
            var secret=Encoding.UTF8.GetBytes(password);
            var key=new byte[32];
            try
            {
                if(Function<Derive>("crypto_pwhash")(key,32,secret,secret.Length,salt,3,67108864,2)!=0)
                    throw new CryptographicException("Unable to derive archive key.");
                return key;
            }
            finally { Array.Clear(secret,0,secret.Length); }
        }

        internal static string Hash(string pin)
        {
            var secret=Encoding.UTF8.GetBytes(pin);
            var hash=new byte[128];
            try
            {
                if(Function<HashPin>("crypto_pwhash_str_alg")(hash,secret,secret.Length,3,67108864,2)!=0)
                    throw new CryptographicException("Unable to protect PIN.");
                return Encoding.ASCII.GetString(hash).TrimEnd('\0');
            }
            finally { Array.Clear(secret,0,secret.Length); }
        }
        internal static bool Verify(string hash,string input)
        {
            if(hash==null || input==null || !hash.StartsWith("$argon2id$v=19$m=65536,t=3,p=1$") || hash.Length>127)
                return false;
            var secret=Encoding.UTF8.GetBytes(input);
            try
            {
                return Function<CheckPin>("crypto_pwhash_str_verify")(Encoding.ASCII.GetBytes(hash.PadRight(128,'\0')),
                    secret,secret.Length)==0;
            }
            finally { Array.Clear(secret,0,secret.Length); }
        }
    }
}
