using System.Collections.Generic;
using BackupSystem.Server.Models;

namespace BackupSystem.Server.ViewModels
{

    public class UserListViewModel
    {
        public string Id { get; set; }
        public string UserName { get; set; }
        public string Email { get; set; }
        public bool EmailConfirmed { get; set; }
        public string PhoneNumber { get; set; }
        public bool PhoneNumberConfirmed { get; set; }
        public bool TwoFactorEnabled { get; set; }
        public IList<string> Roles { get; set; }

        // Kullanıcıya ait makineleri Modal'da göstermek için
        public List<Machine> Machines { get; set; } = new List<Machine>();
    }

    public class CreateUserViewModel
    {
        public string? Email { get; set; }
        public string? Password { get; set; }
        public string? Role { get; set; }
    }



}