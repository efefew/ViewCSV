using System;
using System.Collections.Generic;
using System.Data;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

using Microsoft.Win32;

namespace ViewCSV
{
    public partial class MainWindow : Window
    {
        private string _currentFilePath = string.Empty;

        public MainWindow() => InitializeComponent();

        private async void BtnOpen_Click(object sender, RoutedEventArgs e)
        {
            OpenFileDialog dialog = new OpenFileDialog
            {
                Filter = "CSV файлы (*.csv)|*.csv|Текстовые файлы (*.txt)|*.txt|Все файлы (*.*)|*.*",
                Title = "Выберите CSV файл"
            };

            if (dialog.ShowDialog() == true)
            {
                _currentFilePath = dialog.FileName;
                await LoadCsvAsync();
            }
        }

        private async void Settings_Changed(object sender, RoutedEventArgs e)
        {
            if (!string.IsNullOrEmpty(_currentFilePath) && File.Exists(_currentFilePath))
            {
                await LoadCsvAsync();
            }
        }

        private async Task LoadCsvAsync()
        {
            if (BtnOpen == null || CmbDelimiter == null || CmbEncoding == null || ChkHasHeader == null || TxtStatus == null)
            {
                return;
            }

            BtnOpen.IsEnabled = false;
            TxtStatus.Text = "Загрузка файла...";
            Stopwatch sw = Stopwatch.StartNew();

            try
            {
                string delimiterTag = CmbDelimiter.SelectedItem is ComboBoxItem delimiterItem && delimiterItem.Tag != null ? delimiterItem.Tag.ToString() : "auto";
                string encodingTag = CmbEncoding.SelectedItem is ComboBoxItem encodingItem && encodingItem.Tag != null ? encodingItem.Tag.ToString() : "utf-8";
                bool hasHeader = ChkHasHeader.IsChecked == true;

                Encoding encoding = encodingTag == "windows-1251"
                    ? Encoding.GetEncoding(1251)
                    : Encoding.UTF8;

                DataTable dt = await Task.Run(() => ParseCsvToDataTable(_currentFilePath, encoding, delimiterTag, hasHeader));

                CsvDataGrid.ItemsSource = dt.DefaultView;
                sw.Stop();
                TxtStatus.Text = string.Format("Файл: {0} | Строк: {1:N0} | Столбцов: {2} | Время: {3} мс",
                    Path.GetFileName(_currentFilePath), dt.Rows.Count, dt.Columns.Count, sw.ElapsedMilliseconds);
            }
            catch (Exception ex)
            {
                _ = MessageBox.Show("Ошибка при чтении файла:" + Environment.NewLine + ex.Message, "Ошибка", MessageBoxButton.OK, MessageBoxImage.Error);
                TxtStatus.Text = "Ошибка загрузки";
            }
            finally
            {
                BtnOpen.IsEnabled = true;
            }
        }

        private static DataTable ParseCsvToDataTable(string filePath, Encoding encoding, string delimiterSetting, bool hasHeader)
        {
            DataTable dt = new DataTable();

            using (FileStream fs = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            using (StreamReader reader = new StreamReader(fs, encoding))
            {
                string firstLine = reader.ReadLine();
                if (firstLine == null)
                {
                    return dt;
                }

                char delimiter = delimiterSetting == "auto"
                    ? DetectDelimiter(firstLine)
                    : delimiterSetting[0];

                List<string> firstRowCells = ParseLine(firstLine, delimiter);

                for (int i = 0; i < firstRowCells.Count; i++)
                {
                    string colName = hasHeader && !string.IsNullOrWhiteSpace(firstRowCells[i])
                        ? MakeUniqueColumnName(dt, firstRowCells[i])
                        : "Колонка " + (i + 1);
                    _ = dt.Columns.Add(colName);
                }

                if (!hasHeader)
                {
                    _ = dt.Rows.Add(firstRowCells.ToArray());
                }

                string line;
                while ((line = reader.ReadLine()) != null)
                {
                    if (string.IsNullOrEmpty(line))
                    {
                        continue;
                    }

                    List<string> cells = ParseLine(line, delimiter);

                    while (cells.Count > dt.Columns.Count)
                    {
                        _ = dt.Columns.Add("Колонка " + (dt.Columns.Count + 1));
                    }

                    _ = dt.Rows.Add(cells.ToArray());
                }
            }

            return dt;
        }

        private static char DetectDelimiter(string line)
        {
            int semicolons = 0, commas = 0, tabs = 0;
            bool inQuotes = false;

            foreach (char c in line)
            {
                if (c == '"')
                {
                    inQuotes = !inQuotes;
                }
                else if (!inQuotes)
                {
                    if (c == ';')
                    {
                        semicolons++;
                    }
                    else if (c == ',')
                    {
                        commas++;
                    }
                    else if (c == '\t')
                    {
                        tabs++;
                    }
                }
            }

            if (semicolons >= commas && semicolons >= tabs && semicolons > 0)
            {
                return ';';
            }

            return tabs >= commas && tabs > 0 ? '\t' : ',';
        }

        private static List<string> ParseLine(string line, char delimiter)
        {
            List<string> result = new List<string>();
            StringBuilder current = new StringBuilder();
            bool inQuotes = false;

            for (int i = 0; i < line.Length; i++)
            {
                char c = line[i];

                if (c == '"')
                {
                    if (inQuotes && i + 1 < line.Length && line[i + 1] == '"')
                    {
                        _ = current.Append('"');
                        i++;
                    }
                    else
                    {
                        inQuotes = !inQuotes;
                    }
                }
                else if (c == delimiter && !inQuotes)
                {
                    result.Add(current.ToString());
                    _ = current.Clear();
                }
                else
                {
                    _ = current.Append(c);
                }
            }

            result.Add(current.ToString());
            return result;
        }

        private static string MakeUniqueColumnName(DataTable dt, string baseName)
        {
            string trimmed = baseName.Trim();
            string name = trimmed;
            int counter = 1;
            while (dt.Columns.Contains(name))
            {
                name = trimmed + " (" + counter++ + ")";
            }

            return name;
        }
    }
}
