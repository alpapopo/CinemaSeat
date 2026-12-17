using System;
using System.Text.RegularExpressions;

namespace Cinema.Core
{
    public static class Rules
    {
        // В заказ записываем цену одного места с округлением до копеек.
        public static decimal Price(decimal price, decimal? old, int? discount)
        {
            if (old.HasValue != discount.HasValue || price <= 0 || old <= 0 || discount < 1 || discount > 99)
                throw new ArgumentException("Укажите положительную цену и обе величины скидки (1–99 %). ");
            if (!old.HasValue) return price;
            return Math.Round(old.Value * (100 - discount.Value) / 100m,
                2, MidpointRounding.AwayFromZero);
        }
        public static bool Premium(decimal amount) => amount > 1000m;
        public static string Phone(string text)
        {
            var value = Regex.Replace(text.Trim(), @"[ ()\-]", "");
            if (!Regex.IsMatch(value, @"^(\+?7|8)[0-9]{10}$"))
                throw new ArgumentException("Введите номер из 11 цифр с +7, 7 или 8.");
            return "7" + value.Substring(value.Length - 10);
        }
        public static string Email(string text)
        {
            var email = text.Trim().ToLowerInvariant();
            if (email.Length > 120 || !Regex.IsMatch(email,
                @"^[\p{L}0-9_+%-]+(\.[\p{L}0-9_+%-]+)*@[\p{L}0-9-]+(\.[\p{L}0-9-]+)*\.[\p{L}]{2,}$"))
                throw new ArgumentException("Проверьте адрес электронной почты.");
            return email;
        }
        // Роли 1, 2, 3: пользователь, менеджер, администратор.
        public static bool CanWrite(int role, string table, bool delete)
        {
            return role == 3 || (role == 2 && !delete && table != "Users");
        }
    }
}