using System;
using System.Security.Cryptography;

namespace DataWebAPI.Services
{
    public static class PasswordHasher
    {
        const int SaltSize = 16, KeySize = 32, Iterations = 100000;

        public static Tuple<string, string> Hash(string pwd)
        {
            using var rng = RandomNumberGenerator.Create();
            var salt = new byte[SaltSize];
            rng.GetBytes(salt);

            using var pbkdf2 = new Rfc2898DeriveBytes(pwd, salt, Iterations, HashAlgorithmName.SHA256);
            var key = pbkdf2.GetBytes(KeySize);

            return Tuple.Create(Convert.ToBase64String(key), Convert.ToBase64String(salt));
        }

        public static bool Verify(string pwd, string storedHash, string storedSalt)
        {
            var saltBytes = Convert.FromBase64String(storedSalt);
            using var pbkdf2 = new Rfc2898DeriveBytes(pwd, saltBytes, Iterations, HashAlgorithmName.SHA256);
            var key = pbkdf2.GetBytes(KeySize);
            return Convert.ToBase64String(key) == storedHash;
        }
    }
}