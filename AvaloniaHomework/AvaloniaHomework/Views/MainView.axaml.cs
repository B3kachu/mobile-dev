using System.Linq;
using Avalonia.Controls;
using AvaloniaHomework.Data;
using Microsoft.EntityFrameworkCore;

namespace AvaloniaHomework.Views;

public partial class MainView : UserControl
{
    public MainView()
    {
        // 1. Сначала разметка: элементы с x:Name должны существовать,
        //    иначе в них некуда класть данные.
        InitializeComponent();

        // 2. Готовим базу: создаём файл и таблицы, если их ещё нет, и заполняем
        //    тестовыми данными.
        PrepareDatabase();

        // 3. Только теперь загружаем списки на экраны.
        LoadOverview();
        LoadStudents();
        LoadCoaches();
        LoadSessions();
    }

    // База открывается только через AppDbContext и только на одно действие:
    // каждый метод берёт свой контекст в using и отпускает его в конце.
    private static void PrepareDatabase()
    {
        using var db = new AppDbContext();
        db.Database.EnsureCreated();   // создать файл базы и таблицы, если их нет
        DbSeed.Seed(db);               // заполнить академию тестовыми данными
    }

    // Экран «Обзор»: сводка по всем трём таблицам.
    private void LoadOverview()
    {
        using var db = new AppDbContext();

        var students = db.Students.Count();
        var coaches = db.Coaches.Count();
        var sessions = db.Sessions.Count();
        var revenue = db.Sessions.Sum(s => s.Price);

        StudentsTotal.Text = students.ToString();
        CoachesTotal.Text = coaches.ToString();
        SessionsTotal.Text = sessions.ToString();
        RevenueTotal.Text = $"{revenue:N0} ₽";

        AverageCheck.Text = sessions == 0
            ? "занятий пока нет"
            : $"{revenue / sessions:N0} ₽ за занятие";

        var topCoach = db.Coaches
            .OrderByDescending(c => c.PricePerHour)
            .Select(c => new { c.Nickname, c.FullName, c.PricePerHour })
            .FirstOrDefault();

        TopCoach.Text = topCoach is null
            ? "тренеров пока нет"
            : $"{topCoach.Nickname} ({topCoach.FullName}) — {topCoach.PricePerHour:N0} ₽ за час";
    }

    // Экран «Ученики»: таблица Students.
    private void LoadStudents()
    {
        using var db = new AppDbContext();

        StudentsList.ItemsSource = db.Students
            .OrderByDescending(s => s.FaceitLevel)   // сначала самые сильные
            .ThenBy(s => s.Nickname)
            .ToList();
    }

    // Экран «Тренеры»: таблица Coaches.
    private void LoadCoaches()
    {
        using var db = new AppDbContext();

        CoachesList.ItemsSource = db.Coaches
            .OrderByDescending(c => c.PricePerHour)   // сначала самые дорогие
            .ThenBy(c => c.Nickname)
            .ToList();
    }

    // Экран «Занятия»: связующая таблица Sessions.
    // Include подтягивает ученика и тренера, чтобы в списке были ники, а не Id.
    private void LoadSessions()
    {
        using var db = new AppDbContext();

        SessionsList.ItemsSource = db.Sessions
            .Include(s => s.Student)
            .Include(s => s.Coach)
            .OrderBy(s => s.StartTime)
            .ToList();
    }
}
