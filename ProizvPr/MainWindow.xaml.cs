using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using System.Data;

namespace ProizvPr
{
    public partial class MainWindow : Window
    {
        private readonly AppDbContext _db;
        private User _currentUser;
        private List<Account> _accounts;
        private List<Debt> _debts;
        private List<Service> _services;
        private List<Meter> _meters;
        private List<Reading> _readings;
        private List<Payment> _payments;
        private List<UserAccount> _userAccounts;
        private string _selectedAccountNumber;
        private bool _filterAll = true;

        public MainWindow(User user)
        {
            InitializeComponent();
            _db = new AppDbContext();
            _currentUser = user;
            UserFullName.Text = user.FullName;
            LoadData();
            SetPermissions();
        }

        private void SetPermissions()
        {
            var readingTab = FindName("ReadingTabItem") as TabItem;

            if (_currentUser.Role == "юрлицо")
            {
                if (readingTab != null)
                    readingTab.Visibility = Visibility.Collapsed;
                DeleteAccountButton.Visibility = Visibility.Collapsed;
            }
            else
            {
                if (readingTab != null)
                    readingTab.Visibility = Visibility.Visible;
                DeleteAccountButton.Visibility = Visibility.Visible;
            }
        }

        private void LoadData()
        {
            try
            {
                _currentUser = _db.Users.Find(_currentUser.UserId);

                _accounts = _db.Accounts.ToList();
                _services = _db.Services.ToList();
                _meters = _db.Meters.ToList();
                _readings = _db.Readings.Include(r => r.Meter).ToList();
                _debts = _db.Debts.ToList();
                _payments = _db.Payments.ToList();
                _userAccounts = _db.UserAccs.ToList();

                LoadAccounts();
                LoadPaymentsHistory();
                LoadAccountComboBoxes();
                LoadServiceComboBoxes();
                UpdateStatistics();
                LoadProfile();

                LoadMeterData();
                UpdatePayPeriods();

                var userAccounts = _userAccounts.Where(ua => ua.UserId == _currentUser.UserId)
                                                .Select(ua => ua.AccountNumber)
                                                .ToList();
                if (userAccounts.Any())
                {
                    _selectedAccountNumber = userAccounts.First();
                    LoadDebtsForAccount(_selectedAccountNumber);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Ошибка загрузки данных: {ex.Message}", "Ошибка", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        // ===== ЛИЦЕВЫЕ СЧЕТА =====
        private void LoadAccounts()
        {
            var userAccounts = _userAccounts.Where(ua => ua.UserId == _currentUser.UserId)
                                            .Select(ua => ua.AccountNumber)
                                            .ToList();

            var displayAccounts = _accounts
                .Where(a => userAccounts.Contains(a.AccountNumber))
                .Select(a => new
                {
                    a.AccountNumber,
                    a.Address,
                    TotalDebt = GetTotalDebtForAccount(a.AccountNumber).ToString("F2") + " ₽"
                })
                .ToList();

            AccountsGrid.ItemsSource = displayAccounts;
            AccountsGrid.Columns.Clear();
            AccountsGrid.Columns.Add(new DataGridTextColumn { Header = "Номер Л/С", Binding = new System.Windows.Data.Binding("AccountNumber"), Width = 150 });
            AccountsGrid.Columns.Add(new DataGridTextColumn { Header = "Адрес", Binding = new System.Windows.Data.Binding("Address"), Width = new DataGridLength(1, DataGridLengthUnitType.Star) });
            AccountsGrid.Columns.Add(new DataGridTextColumn { Header = "Сумма долга/аванса", Binding = new System.Windows.Data.Binding("TotalDebt"), Width = 150 });
        }

        // ===== ЗАДОЛЖЕННОСТИ ПО ВЫБРАННОМУ ЛС =====
        private void LoadDebtsForAccount(string accountNumber)
        {
            var accountDebts = _db.Database
                .SqlQueryRaw<UnpaidDebtResult>(
                    "SELECT * FROM view_unpaid_debts WHERE account_number = {0}",
                    accountNumber
                )
                .ToList();

            var displayDebts = accountDebts.Select(d => new
            {
                d.debt_id,
                ServiceName = _services.First(s => s.ServiceId == d.service_id).ServiceName,
                Period = $"{d.period_start:dd.MM.yyyy}",
                Amount = d.balance.ToString("F2") + " ₽"
            }).ToList();

            DebtsGrid.ItemsSource = displayDebts;
            DebtsGrid.Columns.Clear();
            DebtsGrid.Columns.Add(new DataGridTextColumn { Header = "Услуга", Binding = new System.Windows.Data.Binding("ServiceName"), Width = 150 });
            DebtsGrid.Columns.Add(new DataGridTextColumn { Header = "Период", Binding = new System.Windows.Data.Binding("Period"), Width = 120 });
            DebtsGrid.Columns.Add(new DataGridTextColumn { Header = "Остаток", Binding = new System.Windows.Data.Binding("Amount"), Width = 150 });
        }

        private decimal GetTotalDebtForAccount(string accountNumber)
        {
            var result = _db.Database
                .SqlQueryRaw<DebtBalanceResult>(
                    "SELECT * FROM view_debt_balance WHERE account_number = {0}",
                    accountNumber
                )
                .ToList();

            return result.Sum(d => d.balance);
        }

        private decimal GetDebtBalance(Debt debt)
        {
            var result = _db.Database
                .SqlQueryRaw<DebtBalanceResult>(
                    "SELECT * FROM view_debt_balance WHERE debt_id = {0}",
                    debt.DebtId
                )
                .FirstOrDefault();

            return result?.balance ?? 0;
        }

        // ===== ОПЛАТА =====
        private void PayButton_Click(object sender, RoutedEventArgs e)
        {
            if (PayAccountCombo.SelectedItem == null || PayServiceCombo.SelectedItem == null || PayPeriodCombo.SelectedItem == null)
            {
                MessageBox.Show("Заполните все поля!", "Ошибка", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            if (!decimal.TryParse(PayAmountBox.Text, out decimal amount) || amount <= 0)
            {
                MessageBox.Show("Введите корректную сумму!", "Ошибка", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            dynamic acc = PayAccountCombo.SelectedItem;
            dynamic serv = PayServiceCombo.SelectedItem;
            dynamic period = PayPeriodCombo.SelectedItem;

            string accountNumber = acc.AccountNumber;
            int serviceId = serv.ServiceId;
            DateTime periodStart = period.PeriodStart;

            var debt = _debts.FirstOrDefault(d =>
                d.AccountNumber == accountNumber &&
                d.ServiceId == serviceId &&
                d.PeriodStart == periodStart);

            if (debt == null)
            {
                MessageBox.Show("Для выбранных параметров нет задолженности!", "Ошибка", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            var balance = GetDebtBalance(debt);
            var serviceName = _services.First(s => s.ServiceId == serviceId).ServiceName;

            var result = MessageBox.Show($"Оплатить {amount:F2} рублей по услуге \"{serviceName}\" за {periodStart:dd.MM.yyyy}?",
                "Подтверждение оплаты", MessageBoxButton.YesNo, MessageBoxImage.Question);

            if (result == MessageBoxResult.Yes)
            {
                ProcessPayment(accountNumber, serviceId, periodStart, amount);
            }
        }

        private void ProcessPayment(string accountNumber, int serviceId, DateTime periodStart, decimal amount)
        {
            try
            {
                _db.Database.ExecuteSqlRaw(
                    "EXEC sp_pay_debt @account_number, @service_id, @period_start, @amount, @user_id",
                    new SqlParameter("@account_number", accountNumber),
                    new SqlParameter("@service_id", serviceId),
                    new SqlParameter("@period_start", periodStart),
                    new SqlParameter("@amount", amount),
                    new SqlParameter("@user_id", _currentUser.UserId)
                );

                var newPayment = new Payment
                {
                    AccountNumber = accountNumber,
                    ServiceId = serviceId,
                    PeriodStart = periodStart,
                    PeriodEnd = periodStart.AddMonths(1).AddDays(-1),
                    PaymentDate = DateTime.Now,
                    Amount = amount,
                    Status = "Успешно",
                    WhoCreated = _currentUser.UserId
                };
                _payments.Add(newPayment);

                LoadAccounts();
                LoadPaymentsHistory();
                UpdateStatistics();
                UpdatePayPeriods();
                LoadDebtsForAccount(accountNumber);

                MessageBox.Show("Платеж успешно выполнен!", "Успех", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Ошибка при оплате: {ex.Message}", "Ошибка", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        // ===== ПОКАЗАНИЯ =====
        private void LoadMeterData()
        {
            if (ReadingAccountCombo.SelectedItem == null || ReadingServiceCombo.SelectedItem == null)
            {
                MeterNumberBox.Text = "—";
                PreviousValueBox.Text = "—";
                return;
            }

            dynamic acc = ReadingAccountCombo.SelectedItem;
            dynamic serv = ReadingServiceCombo.SelectedItem;

            string accountNumber = acc.AccountNumber;
            int serviceId = serv.ServiceId;

            var meter = _meters.FirstOrDefault(m => m.AccountNumber == accountNumber && m.ServiceId == serviceId);
            if (meter != null)
            {
                MeterNumberBox.Text = meter.FactoryNumber;

                var lastReading = _db.Database
                    .SqlQueryRaw<LastReadingResult>(
                        "SELECT TOP 1 meter_id, current_value, reading_date FROM readings WHERE meter_id = {0} ORDER BY reading_date DESC",
                        meter.MeterId
                    )
                    .FirstOrDefault();

                PreviousValueBox.Text = lastReading?.current_value.ToString("F3") ?? "0.000";
            }
            else
            {
                MeterNumberBox.Text = "Счетчик не найден";
                PreviousValueBox.Text = "—";
            }
        }

        private void SaveReading_Click(object sender, RoutedEventArgs e)
        {
            if (ReadingAccountCombo.SelectedItem == null || ReadingServiceCombo.SelectedItem == null)
            {
                MessageBox.Show("Выберите лицевой счет и услугу!", "Ошибка", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            if (!decimal.TryParse(CurrentValueBox.Text, out decimal currentValue))
            {
                MessageBox.Show("Введите корректные показания!", "Ошибка", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            dynamic acc = ReadingAccountCombo.SelectedItem;
            dynamic serv = ReadingServiceCombo.SelectedItem;

            string accountNumber = acc.AccountNumber;
            int serviceId = serv.ServiceId;

            var meter = _meters.FirstOrDefault(m => m.AccountNumber == accountNumber && m.ServiceId == serviceId);
            if (meter == null)
            {
                MessageBox.Show("Для выбранного ЛС и услуги нет счетчика!", "Ошибка", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            // ===== ПРОВЕРКА, ЧТО ПОКАЗАНИЯ НЕ МЕНЬШЕ ПРЕДЫДУЩИХ =====
            var lastReading = _db.Database
                .SqlQueryRaw<LastReadingResult>(
                    "SELECT TOP 1 meter_id, current_value, reading_date FROM readings WHERE meter_id = {0} ORDER BY reading_date DESC",
                    meter.MeterId
                )
                .FirstOrDefault();

            decimal previousValue = lastReading?.current_value ?? 0;

            if (currentValue < previousValue)
            {
                MessageBox.Show($"Текущие показания не могут быть меньше предыдущих ({previousValue:F3})!", "Ошибка", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            try
            {
                _db.Database.ExecuteSqlRaw(
                    "INSERT INTO readings (meter_id, current_value, reading_date, who_created) VALUES ({0}, {1}, {2}, {3})",
                    meter.MeterId, currentValue, DateTime.Today, _currentUser.UserId
                );

                _readings = _db.Readings.Include(r => r.Meter).ToList();
                _meters = _db.Meters.ToList();

                LoadMeterData();

                CurrentValueBox.Text = "0.000";

                // Обновляем остальное
                LoadAccounts();
                LoadPaymentsHistory();
                UpdateStatistics();
                UpdatePayPeriods();

                if (!string.IsNullOrEmpty(_selectedAccountNumber))
                {
                    LoadDebtsForAccount(_selectedAccountNumber);
                }

                MessageBox.Show("Показания успешно сохранены!", "Успех", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Ошибка при сохранении показаний: {ex.Message}", "Ошибка", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        // ===== ИСТОРИЯ ПЛАТЕЖЕЙ =====
        private void LoadPaymentsHistory()
        {
            var userAccounts = _userAccounts.Where(ua => ua.UserId == _currentUser.UserId)
                                            .Select(ua => ua.AccountNumber)
                                            .ToList();

            if (!userAccounts.Any())
            {
                PaymentsGrid.ItemsSource = null;
                return;
            }

            string query;
            if (_filterAll)
            {
                query = string.Join(",", userAccounts.Select(a => $"'{a}'"));
            }
            else
            {
                query = $"'{_selectedAccountNumber}'";
            }

            var displayPayments = _db.Database
                .SqlQueryRaw<PaymentFullResult>(
                    $"SELECT * FROM view_payments_full WHERE account_number IN ({query}) ORDER BY payment_date DESC"
                )
                .ToList();

            var displayData = displayPayments.Select(p => new
            {
                p.account_number,
                p.address,
                p.service_name,
                Period = $"{p.period_start:dd.MM.yyyy}",
                payment_date = p.payment_date.ToString("dd.MM.yyyy HH:mm"),
                Amount = p.amount.ToString("F2") + " ₽",
                p.status
            }).ToList();

            PaymentsGrid.ItemsSource = displayData;
        }

        private void FilterAll_Click(object sender, RoutedEventArgs e)
        {
            _filterAll = true;
            LoadPaymentsHistory();
        }

        private void FilterCurrent_Click(object sender, RoutedEventArgs e)
        {
            if (string.IsNullOrEmpty(_selectedAccountNumber))
            {
                MessageBox.Show("Сначала выберите лицевой счет в разделе 'Мои счета'!", "Ошибка", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            _filterAll = false;
            LoadPaymentsHistory();
        }

        // ===== ПРОФИЛЬ =====
        private void LoadProfile()
        {
            ProfilePhone.Text = _currentUser.Phone;
            ProfileFullName.Text = _currentUser.FullName;
            ProfileEmail.Text = _currentUser.Email;
            ProfileDateOfBirth.SelectedDate = _currentUser.DateOfBirth;
        }

        private void ProfileEmail_TextChanged(object sender, TextChangedEventArgs e)
        {
            var textBox = sender as TextBox;
            if (textBox == null) return;

            string allowedChars = "abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789@._-";

            string newText = "";
            foreach (char c in textBox.Text)
            {
                if (allowedChars.Contains(c))
                {
                    newText += c;
                }
            }

            if (textBox.Text != newText)
            {
                textBox.Text = newText;
                textBox.SelectionStart = textBox.Text.Length;
                textBox.SelectionLength = 0;
            }
        }

        private void SaveProfile_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var user = _db.Users.Find(_currentUser.UserId);
                if (user == null)
                {
                    MessageBox.Show("Пользователь не найден!", "Ошибка", MessageBoxButton.OK, MessageBoxImage.Error);
                    return;
                }

                user.FullName = ProfileFullName.Text;
                user.Email = ProfileEmail.Text;
                user.DateOfBirth = ProfileDateOfBirth.SelectedDate;

                _db.SaveChanges();
                _currentUser = user;
                UserFullName.Text = user.FullName;

                MessageBox.Show("Профиль успешно обновлен!", "Успех", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Ошибка при сохранении профиля: {ex.Message}", "Ошибка", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        // ===== КОМБОБОКСЫ =====
        private void LoadAccountComboBoxes()
        {
            var userAccounts = _userAccounts.Where(ua => ua.UserId == _currentUser.UserId).Select(ua => ua.AccountNumber).ToList();
            var items = _accounts
                .Where(a => userAccounts.Contains(a.AccountNumber))
                .Select(a => new { a.AccountNumber, DisplayName = $"{a.AccountNumber} — {a.Address}" })
                .ToList();

            ReadingAccountCombo.ItemsSource = items;
            ReadingAccountCombo.SelectedValuePath = "AccountNumber";
            ReadingAccountCombo.DisplayMemberPath = "DisplayName";
            if (items.Any()) ReadingAccountCombo.SelectedIndex = 0;

            PayAccountCombo.ItemsSource = items;
            PayAccountCombo.SelectedValuePath = "AccountNumber";
            PayAccountCombo.DisplayMemberPath = "DisplayName";
            if (items.Any()) PayAccountCombo.SelectedIndex = 0;
        }

        private void LoadServiceComboBoxes()
        {
            var forReading = _services.Where(s => s.ServiceId == 2 || s.ServiceId == 3)
                .Select(s => new { s.ServiceId, s.ServiceName }).ToList();
            ReadingServiceCombo.ItemsSource = forReading;
            ReadingServiceCombo.SelectedValuePath = "ServiceId";
            ReadingServiceCombo.DisplayMemberPath = "ServiceName";
            if (forReading.Any()) ReadingServiceCombo.SelectedIndex = 0;

            var forPay = _services.Select(s => new { s.ServiceId, s.ServiceName }).ToList();
            PayServiceCombo.ItemsSource = forPay;
            PayServiceCombo.SelectedValuePath = "ServiceId";
            PayServiceCombo.DisplayMemberPath = "ServiceName";
            if (forPay.Any()) PayServiceCombo.SelectedIndex = 0;
        }

        private void UpdatePayPeriods()
        {
            if (PayAccountCombo.SelectedItem == null || PayServiceCombo.SelectedItem == null)
            {
                PayPeriodCombo.ItemsSource = null;
                PayRemainingDebt.Text = "0,00 ₽";
                return;
            }

            dynamic acc = PayAccountCombo.SelectedItem;
            dynamic serv = PayServiceCombo.SelectedItem;

            string accountNumber = acc.AccountNumber;
            int serviceId = serv.ServiceId;

            var periods = _debts
                .Where(d => d.AccountNumber == accountNumber && d.ServiceId == serviceId)
                .Select(d => new
                {
                    d.PeriodStart,
                    DisplayName = $"{d.PeriodStart:dd.MM.yyyy}"
                })
                .Distinct()
                .ToList();

            PayPeriodCombo.ItemsSource = periods;
            PayPeriodCombo.SelectedValuePath = "PeriodStart";
            PayPeriodCombo.DisplayMemberPath = "DisplayName";

            if (periods.Any())
            {
                PayPeriodCombo.SelectedIndex = 0;
                var first = periods.First();
                var debt = _debts.First(d =>
                    d.AccountNumber == accountNumber &&
                    d.ServiceId == serviceId &&
                    d.PeriodStart == first.PeriodStart);
                var balance = GetDebtBalance(debt);
                PayRemainingDebt.Text = balance.ToString("F2") + " ₽";
                PayAmountBox.Text = balance.ToString("F2");
                PayTotalText.Text = balance.ToString("F2") + " ₽";
            }
            else
            {
                PayAmountBox.Text = "";
                PayRemainingDebt.Text = "0,00 ₽";
                PayTotalText.Text = "0,00 ₽";
            }
        }

        private void UpdatePayTotal()
        {
            if (!decimal.TryParse(PayAmountBox.Text, out decimal amt))
            {
                PayTotalText.Text = "0,00 ₽";
                return;
            }
            PayTotalText.Text = amt.ToString("F2") + " ₽";
        }

        // ===== СТАТИСТИКА =====
        private void UpdateStatistics()
        {
            var userAccounts = _userAccounts.Where(ua => ua.UserId == _currentUser.UserId)
                                            .Select(ua => ua.AccountNumber)
                                            .ToList();

            if (!userAccounts.Any())
            {
                UnpaidCount.Text = "0";
                TotalDebt.Text = "0,00 ₽";
                AccountsCount.Text = "0";
                return;
            }

            var query = string.Join(",", userAccounts.Select(a => $"'{a}'"));
            var unpaid = _db.Database
                .SqlQueryRaw<UnpaidDebtResult>(
                    $"SELECT * FROM view_unpaid_debts WHERE account_number IN ({query})"
                )
                .ToList();

            UnpaidCount.Text = unpaid.Count.ToString();
            TotalDebt.Text = unpaid.Sum(d => d.balance).ToString("F2") + " ₽";
            AccountsCount.Text = userAccounts.Count.ToString();
        }

        // ===== ОБРАБОТЧИКИ =====
        private void ReadingAccountCombo_SelectionChanged(object sender, SelectionChangedEventArgs e) => LoadMeterData();
        private void ReadingServiceCombo_SelectionChanged(object sender, SelectionChangedEventArgs e) => LoadMeterData();
        private void PayAccountCombo_SelectionChanged(object sender, SelectionChangedEventArgs e) => UpdatePayPeriods();
        private void PayServiceCombo_SelectionChanged(object sender, SelectionChangedEventArgs e) => UpdatePayPeriods();

        private void PayPeriodCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (PayPeriodCombo.SelectedItem == null) return;
            dynamic period = PayPeriodCombo.SelectedItem;
            dynamic acc = PayAccountCombo.SelectedItem;
            dynamic serv = PayServiceCombo.SelectedItem;

            var debt = _debts.First(d =>
                d.AccountNumber == acc.AccountNumber &&
                d.ServiceId == serv.ServiceId &&
                d.PeriodStart == period.PeriodStart);

            var balance = GetDebtBalance(debt);
            PayRemainingDebt.Text = balance.ToString("F2") + " ₽";
            PayAmountBox.Text = balance.ToString("F2");
            PayTotalText.Text = balance.ToString("F2") + " ₽";
        }

        private void PayAmountBox_TextChanged(object sender, TextChangedEventArgs e) => UpdatePayTotal();

        private void Refresh_Click(object sender, RoutedEventArgs e)
        {
            _accounts = _db.Accounts.ToList();
            _services = _db.Services.ToList();
            _meters = _db.Meters.ToList();
            _readings = _db.Readings.Include(r => r.Meter).ToList();
            _debts = _db.Debts.ToList();
            _payments = _db.Payments.ToList();
            _userAccounts = _db.UserAccs.ToList();

            LoadAccounts();
            LoadPaymentsHistory();
            UpdateStatistics();
            UpdatePayPeriods();
            LoadMeterData();

            if (!string.IsNullOrEmpty(_selectedAccountNumber))
            {
                LoadDebtsForAccount(_selectedAccountNumber);
            }
        }

        private void LogoutButton_Click(object sender, RoutedEventArgs e)
        {
            var result = MessageBox.Show("Вы уверены, что хотите выйти?", "Выход", MessageBoxButton.YesNo, MessageBoxImage.Question);
            if (result == MessageBoxResult.Yes)
            {
                var loginWindow = new LoginWindow();
                loginWindow.Show();
                this.Close();
            }
        }

        private void DeleteAccountButton_Click(object sender, RoutedEventArgs e)
        {
            var selected = AccountsGrid.SelectedItem as dynamic;
            if (selected == null)
            {
                MessageBox.Show("Выберите лицевой счет для удаления!", "Ошибка",
                                MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            string accountNumber = selected.AccountNumber;

            var hasDebts = _debts.Any(d => d.AccountNumber == accountNumber);
            if (hasDebts)
            {
                var debtCount = _debts.Count(d => d.AccountNumber == accountNumber);
                var result = MessageBox.Show(
                    $"У этого ЛС есть {debtCount} задолженностей. Вы уверены, что хотите удалить его из профиля?\n\n" +
                    "Сам ЛС не удалится, только связь с вашим аккаунтом.",
                    "Подтверждение удаления",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Warning);

                if (result != MessageBoxResult.Yes) return;
            }
            else
            {
                var result = MessageBox.Show(
                    $"Удалить ЛС {accountNumber} из вашего профиля?\n\n" +
                    "Сам ЛС не удалится, только связь с вашим аккаунтом.",
                    "Подтверждение удаления",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Question);

                if (result != MessageBoxResult.Yes) return;
            }

            try
            {
                var userAccount = _db.UserAccs.FirstOrDefault(ua =>
                    ua.UserId == _currentUser.UserId &&
                    ua.AccountNumber == accountNumber);

                if (userAccount == null)
                {
                    MessageBox.Show("Этот ЛС не привязан к вашему аккаунту!", "Ошибка",
                                    MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }

                _db.Database.ExecuteSqlRaw(
                    "EXEC sp_remove_account_from_user @user_id, @account_number",
                    new SqlParameter("@user_id", _currentUser.UserId),
                    new SqlParameter("@account_number", accountNumber)
                );

                _userAccounts.Remove(userAccount);

                LoadAccounts();
                LoadPaymentsHistory();
                UpdateStatistics();
                LoadAccountComboBoxes();
                UpdatePayPeriods();

                MessageBox.Show($"ЛС {accountNumber} удалён из вашего профиля!", "Успех",
                                MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Ошибка при удалении ЛС: {ex.Message}", "Ошибка",
                                MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        // Обработчик выбора ЛС в таблице
        private void AccountsGrid_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            var selected = AccountsGrid.SelectedItem as dynamic;
            if (selected == null) return;
            _selectedAccountNumber = selected.AccountNumber;
            LoadDebtsForAccount(_selectedAccountNumber);
        }
    }
}