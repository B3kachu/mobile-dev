using System;
using System.Linq;
using Avalonia.Controls;
using Avalonia.Media;
using AvaloniaHomework.Data;
using Microsoft.EntityFrameworkCore;

namespace AvaloniaHomework.Views;

public partial class MainView : UserControl
{
    private static readonly IBrush ErrorBrush = Brush.Parse("#C42B1C");
    private static readonly IBrush SuccessBrush = Brush.Parse("#0F7B0F");

    public MainView()
    {
        // 1. Сначала разметка: элементы с x:Name должны существовать,
        //    иначе в них некуда класть данные.
        InitializeComponent();

        // 2. Готовим базу: создаём файл и таблицы, если их ещё нет, и заполняем
        //    тестовыми данными.
        PrepareDatabase();

        // 3. Только теперь загружаем списки на экраны.
        ReloadEverything();
    }

    // База открывается только через AppDbContext и только на одно действие:
    // каждый метод берёт свой контекст в using и отпускает его в конце.
    private static void PrepareDatabase()
    {
        using var db = new AppDbContext();
        db.Database.EnsureCreated();   // создать файл базы и таблицы, если их нет
        DbSeed.Seed(db);               // заполнить академию тестовыми данными
    }

    // После любого изменения перечитываем все списки и выпадающие списки,
    // чтобы данные обновились на всех вкладках сразу.
    private void ReloadEverything()
    {
        LoadOverview();
        LoadStudents();
        LoadCoaches();
        LoadSessions();
    }

    private static void ShowError(TextBlock target, string text)
    {
        target.Text = text;
        target.Foreground = ErrorBrush;
    }

    private static void ShowSuccess(TextBlock target, string text)
    {
        target.Text = text;
        target.Foreground = SuccessBrush;
    }

    // ---------------------------------------------------------------- Обзор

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

    // ------------------------------------------------------------- Ученики

    private void LoadStudents()
    {
        using var db = new AppDbContext();

        StudentsList.ItemsSource = db.Students
            .OrderByDescending(s => s.FaceitLevel)   // сначала самые сильные
            .ThenBy(s => s.Nickname)
            .ToList();
    }

    // Выбор в списке заполняет поля карточки.
    // Когда список перечитывается, выбор сбрасывается и SelectedItem приходит null —
    // это штатная ситуация, обработчик просто ничего не делает.
    private void StudentsList_SelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (StudentsList.SelectedItem is not Student student)
            return;

        StudentFullName.Text = student.FullName;
        StudentNickname.Text = student.Nickname;
        StudentBirthDate.SelectedDate = student.BirthDate;
        StudentPhone.Text = student.Phone ?? "";
        StudentFaceit.Text = student.FaceitLevel.ToString();
        StudentRole.Text = student.PreferredRole;
        StudentActive.IsChecked = student.IsActive;
    }

    // Проверяем введённое до записи в базу: пустые поля, числа, выбранная дата.
    private (Student? Value, string? Error) ReadStudentForm()
    {
        var fullName = StudentFullName.Text?.Trim();
        if (string.IsNullOrWhiteSpace(fullName))
            return (null, "Заполните поле «Фамилия и имя»");

        var nickname = StudentNickname.Text?.Trim();
        if (string.IsNullOrWhiteSpace(nickname))
            return (null, "Заполните поле «Ник»");

        if (StudentBirthDate.SelectedDate is not { } birthDate)
            return (null, "Выберите дату рождения");

        var faceitText = StudentFaceit.Text?.Trim();
        if (string.IsNullOrWhiteSpace(faceitText))
            return (null, "Заполните поле «Уровень Faceit»");
        if (!int.TryParse(faceitText, out var faceitLevel))
            return (null, "Поле «Уровень Faceit» должно быть числом");
        if (faceitLevel < 1 || faceitLevel > 10)
            return (null, "Уровень Faceit должен быть от 1 до 10");

        var role = StudentRole.Text?.Trim();
        if (string.IsNullOrWhiteSpace(role))
            return (null, "Заполните поле «Роль в команде»");

        var phone = StudentPhone.Text?.Trim();

        var student = new Student
        {
            FullName = fullName,
            Nickname = nickname,
            BirthDate = birthDate.Date,
            Phone = string.IsNullOrWhiteSpace(phone) ? null : phone,
            FaceitLevel = faceitLevel,
            PreferredRole = role,
            IsActive = StudentActive.IsChecked == true,
        };

        return (student, null);
    }

    private void AddStudent_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        var (student, error) = ReadStudentForm();
        if (student is null)
        {
            ShowError(StudentsMessage, error!);
            return;
        }

        using var db = new AppDbContext();
        db.Students.Add(student);

        try
        {
            db.SaveChanges();
        }
        catch (Exception ex)
        {
            ShowError(StudentsMessage, "Не удалось сохранить ученика: " + ex.Message);
            return;
        }

        ReloadEverything();
        ShowSuccess(StudentsMessage, $"Ученик «{student.Nickname}» добавлен");
    }

    private void SaveStudent_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        if (StudentsList.SelectedItem is not Student selected)
        {
            ShowError(StudentsMessage, "Выберите ученика в списке, чтобы сохранить изменения");
            return;
        }

        var (form, error) = ReadStudentForm();
        if (form is null)
        {
            ShowError(StudentsMessage, error!);
            return;
        }

        using var db = new AppDbContext();

        // Запись берём из базы заново по Id, а не правим объект из списка.
        var student = db.Students.FirstOrDefault(s => s.Id == selected.Id);
        if (student is null)
        {
            ShowError(StudentsMessage, "Этого ученика уже нет в базе — обновите список");
            ReloadEverything();
            return;
        }

        student.FullName = form.FullName;
        student.Nickname = form.Nickname;
        student.BirthDate = form.BirthDate;
        student.Phone = form.Phone;
        student.FaceitLevel = form.FaceitLevel;
        student.PreferredRole = form.PreferredRole;
        student.IsActive = form.IsActive;

        try
        {
            db.SaveChanges();
        }
        catch (Exception ex)
        {
            ShowError(StudentsMessage, "Не удалось сохранить изменения: " + ex.Message);
            return;
        }

        ReloadEverything();
        ShowSuccess(StudentsMessage, $"Изменения ученика «{student.Nickname}» сохранены");
    }

    private void DeleteStudent_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        if (StudentsList.SelectedItem is not Student selected)
        {
            ShowError(StudentsMessage, "Выберите ученика в списке, чтобы удалить запись");
            return;
        }

        using var db = new AppDbContext();

        var student = db.Students.FirstOrDefault(s => s.Id == selected.Id);
        if (student is null)
        {
            ShowError(StudentsMessage, "Этого ученика уже нет в базе — обновите список");
            ReloadEverything();
            return;
        }

        // Сколько занятий уйдёт вместе с учеником: внешний ключ обязательный,
        // поэтому EF удаляет занятия каскадом.
        var sessionsCount = db.Sessions.Count(s => s.StudentId == student.Id);
        var nickname = student.Nickname;

        db.Students.Remove(student);

        try
        {
            db.SaveChanges();
        }
        catch (Exception ex)
        {
            ShowError(StudentsMessage, "Не удалось удалить ученика: " + ex.Message);
            return;
        }

        ReloadEverything();

        ShowSuccess(StudentsMessage, sessionsCount == 0
            ? $"Ученик «{nickname}» удалён"
            : $"Ученик «{nickname}» удалён вместе с занятиями: {sessionsCount}");
    }

    // -------------------------------------------------------------- Тренеры

    private void LoadCoaches()
    {
        using var db = new AppDbContext();

        CoachesList.ItemsSource = db.Coaches
            .OrderByDescending(c => c.PricePerHour)   // сначала самые дорогие
            .ThenBy(c => c.Nickname)
            .ToList();
    }

    private void CoachesList_SelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (CoachesList.SelectedItem is not Coach coach)
            return;

        CoachFullName.Text = coach.FullName;
        CoachNickname.Text = coach.Nickname;
        CoachSpecialization.Text = coach.Specialization;
        CoachExperience.Text = coach.ExperienceYears.ToString();
        CoachPrice.Text = coach.PricePerHour.ToString();
        CoachPro.IsChecked = coach.WasPro;
    }

    private (Coach? Value, string? Error) ReadCoachForm()
    {
        var fullName = CoachFullName.Text?.Trim();
        if (string.IsNullOrWhiteSpace(fullName))
            return (null, "Заполните поле «Фамилия и имя»");

        var nickname = CoachNickname.Text?.Trim();
        if (string.IsNullOrWhiteSpace(nickname))
            return (null, "Заполните поле «Ник»");

        var specialization = CoachSpecialization.Text?.Trim();
        if (string.IsNullOrWhiteSpace(specialization))
            return (null, "Заполните поле «Специализация»");

        var experienceText = CoachExperience.Text?.Trim();
        if (string.IsNullOrWhiteSpace(experienceText))
            return (null, "Заполните поле «Тренерский стаж»");
        if (!int.TryParse(experienceText, out var experience))
            return (null, "Поле «Тренерский стаж» должно быть числом");
        if (experience < 0)
            return (null, "Тренерский стаж не может быть отрицательным");

        var priceText = CoachPrice.Text?.Trim();
        if (string.IsNullOrWhiteSpace(priceText))
            return (null, "Заполните поле «Стоимость часа»");
        if (!int.TryParse(priceText, out var price))
            return (null, "Поле «Стоимость часа» должно быть числом");
        if (price < 0)
            return (null, "Стоимость часа не может быть отрицательной");

        var coach = new Coach
        {
            FullName = fullName,
            Nickname = nickname,
            Specialization = specialization,
            ExperienceYears = experience,
            WasPro = CoachPro.IsChecked == true,
            PricePerHour = price,
        };

        return (coach, null);
    }

    private void AddCoach_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        var (coach, error) = ReadCoachForm();
        if (coach is null)
        {
            ShowError(CoachesMessage, error!);
            return;
        }

        using var db = new AppDbContext();
        db.Coaches.Add(coach);

        try
        {
            db.SaveChanges();
        }
        catch (Exception ex)
        {
            ShowError(CoachesMessage, "Не удалось сохранить тренера: " + ex.Message);
            return;
        }

        ReloadEverything();
        ShowSuccess(CoachesMessage, $"Тренер «{coach.Nickname}» добавлен");
    }

    private void SaveCoach_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        if (CoachesList.SelectedItem is not Coach selected)
        {
            ShowError(CoachesMessage, "Выберите тренера в списке, чтобы сохранить изменения");
            return;
        }

        var (form, error) = ReadCoachForm();
        if (form is null)
        {
            ShowError(CoachesMessage, error!);
            return;
        }

        using var db = new AppDbContext();

        var coach = db.Coaches.FirstOrDefault(c => c.Id == selected.Id);
        if (coach is null)
        {
            ShowError(CoachesMessage, "Этого тренера уже нет в базе — обновите список");
            ReloadEverything();
            return;
        }

        coach.FullName = form.FullName;
        coach.Nickname = form.Nickname;
        coach.Specialization = form.Specialization;
        coach.ExperienceYears = form.ExperienceYears;
        coach.WasPro = form.WasPro;
        coach.PricePerHour = form.PricePerHour;

        try
        {
            db.SaveChanges();
        }
        catch (Exception ex)
        {
            ShowError(CoachesMessage, "Не удалось сохранить изменения: " + ex.Message);
            return;
        }

        ReloadEverything();
        ShowSuccess(CoachesMessage, $"Изменения тренера «{coach.Nickname}» сохранены");
    }

    private void DeleteCoach_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        if (CoachesList.SelectedItem is not Coach selected)
        {
            ShowError(CoachesMessage, "Выберите тренера в списке, чтобы удалить запись");
            return;
        }

        using var db = new AppDbContext();

        var coach = db.Coaches.FirstOrDefault(c => c.Id == selected.Id);
        if (coach is null)
        {
            ShowError(CoachesMessage, "Этого тренера уже нет в базе — обновите список");
            ReloadEverything();
            return;
        }

        var sessionsCount = db.Sessions.Count(s => s.CoachId == coach.Id);
        var nickname = coach.Nickname;

        db.Coaches.Remove(coach);

        try
        {
            db.SaveChanges();
        }
        catch (Exception ex)
        {
            ShowError(CoachesMessage, "Не удалось удалить тренера: " + ex.Message);
            return;
        }

        ReloadEverything();

        ShowSuccess(CoachesMessage, sessionsCount == 0
            ? $"Тренер «{nickname}» удалён"
            : $"Тренер «{nickname}» удалён вместе с занятиями: {sessionsCount}");
    }

    // -------------------------------------------------------------- Занятия

    // В списке занятий нужны ники, поэтому подтягиваем ученика и тренера через Include.
    // Заодно заполняем выпадающие списки на экране занятий.
    private void LoadSessions()
    {
        using var db = new AppDbContext();

        SessionStudentCombo.ItemsSource = db.Students
            .OrderBy(s => s.Nickname)
            .ToList();

        SessionCoachCombo.ItemsSource = db.Coaches
            .OrderBy(c => c.Nickname)
            .ToList();

        SessionsList.ItemsSource = db.Sessions
            .Include(s => s.Student)
            .Include(s => s.Coach)
            .OrderBy(s => s.StartTime)
            .ToList();
    }

    private void SessionsList_SelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (SessionsList.SelectedItem is not Session session)
            return;

        if (SessionStudentCombo.ItemsSource is System.Collections.IEnumerable students)
        {
            SessionStudentCombo.SelectedItem = students
                .OfType<Student>()
                .FirstOrDefault(s => s.Id == session.StudentId);
        }

        if (SessionCoachCombo.ItemsSource is System.Collections.IEnumerable coaches)
        {
            SessionCoachCombo.SelectedItem = coaches
                .OfType<Coach>()
                .FirstOrDefault(c => c.Id == session.CoachId);
        }

        SessionDate.SelectedDate = session.StartTime;
        SessionTime.SelectedTime = session.StartTime.TimeOfDay;
        SessionDuration.Text = session.DurationMinutes.ToString();
        SessionPrice.Text = session.Price.ToString();
        SessionTopic.Text = session.Topic ?? "";
        SessionOnline.IsChecked = session.IsOnline;
    }

    private (Session? Value, string? Error) ReadSessionForm()
    {
        if (SessionStudentCombo.SelectedItem is not Student student)
            return (null, "Выберите ученика в выпадающем списке");
        if (SessionCoachCombo.SelectedItem is not Coach coach)
            return (null, "Выберите тренера в выпадающем списке");
        if (SessionDate.SelectedDate is not { } date)
            return (null, "Выберите дату занятия");

        var durationText = SessionDuration.Text?.Trim();
        if (string.IsNullOrWhiteSpace(durationText))
            return (null, "Заполните поле «Длительность»");
        if (!int.TryParse(durationText, out var duration))
            return (null, "Поле «Длительность» должно быть числом");
        if (duration <= 0)
            return (null, "Длительность должна быть больше нуля");

        var priceText = SessionPrice.Text?.Trim();
        if (string.IsNullOrWhiteSpace(priceText))
            return (null, "Заполните поле «Стоимость»");
        if (!int.TryParse(priceText, out var price))
            return (null, "Поле «Стоимость» должно быть числом");
        if (price < 0)
            return (null, "Стоимость не может быть отрицательной");

        var time = SessionTime.SelectedTime ?? TimeSpan.Zero;
        var topic = SessionTopic.Text?.Trim();

        var session = new Session
        {
            // В связующую таблицу пишем Id выбранных записей, а не сами объекты:
            // объекты из выпадающего списка загружены другим контекстом, и EF
            // попытался бы вставить их в базу ещё раз.
            StudentId = student.Id,
            CoachId = coach.Id,
            StartTime = date.Date + time,
            DurationMinutes = duration,
            Price = price,
            Topic = string.IsNullOrWhiteSpace(topic) ? null : topic,
            IsOnline = SessionOnline.IsChecked == true,
        };

        return (session, null);
    }

    private void AddSession_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        var (session, error) = ReadSessionForm();
        if (session is null)
        {
            ShowError(SessionsMessage, error!);
            return;
        }

        using var db = new AppDbContext();
        db.Sessions.Add(session);

        try
        {
            db.SaveChanges();
        }
        catch (Exception ex)
        {
            ShowError(SessionsMessage, "Не удалось сохранить занятие: " + ex.Message);
            return;
        }

        ReloadEverything();
        ShowSuccess(SessionsMessage, $"Занятие на {session.StartTime:dd.MM.yyyy HH:mm} добавлено");
    }

    private void SaveSession_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        if (SessionsList.SelectedItem is not Session selected)
        {
            ShowError(SessionsMessage, "Выберите занятие в списке, чтобы сохранить изменения");
            return;
        }

        var (form, error) = ReadSessionForm();
        if (form is null)
        {
            ShowError(SessionsMessage, error!);
            return;
        }

        using var db = new AppDbContext();

        var session = db.Sessions.FirstOrDefault(s => s.Id == selected.Id);
        if (session is null)
        {
            ShowError(SessionsMessage, "Этого занятия уже нет в базе — обновите список");
            ReloadEverything();
            return;
        }

        session.StudentId = form.StudentId;
        session.CoachId = form.CoachId;
        session.StartTime = form.StartTime;
        session.DurationMinutes = form.DurationMinutes;
        session.Price = form.Price;
        session.Topic = form.Topic;
        session.IsOnline = form.IsOnline;

        try
        {
            db.SaveChanges();
        }
        catch (Exception ex)
        {
            ShowError(SessionsMessage, "Не удалось сохранить изменения: " + ex.Message);
            return;
        }

        ReloadEverything();
        ShowSuccess(SessionsMessage, $"Занятие на {session.StartTime:dd.MM.yyyy HH:mm} сохранено");
    }

    private void DeleteSession_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        if (SessionsList.SelectedItem is not Session selected)
        {
            ShowError(SessionsMessage, "Выберите занятие в списке, чтобы удалить запись");
            return;
        }

        using var db = new AppDbContext();

        var session = db.Sessions.FirstOrDefault(s => s.Id == selected.Id);
        if (session is null)
        {
            ShowError(SessionsMessage, "Этого занятия уже нет в базе — обновите список");
            ReloadEverything();
            return;
        }

        var startTime = session.StartTime;
        db.Sessions.Remove(session);

        try
        {
            db.SaveChanges();
        }
        catch (Exception ex)
        {
            ShowError(SessionsMessage, "Не удалось удалить занятие: " + ex.Message);
            return;
        }

        ReloadEverything();
        ShowSuccess(SessionsMessage, $"Занятие на {startTime:dd.MM.yyyy HH:mm} удалено");
    }
}
