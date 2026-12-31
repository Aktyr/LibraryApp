using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml.Linq;
using LibApp.Core.Resources;
using NUnit.Framework;

namespace LibApp.ApplicationTests.Architecture;

/// <summary>
/// Архитектурные тесты согласования ключей ресурсов <c>.resx</c> и перечислений ключей.
/// Гарантируют, что переименование ключа в <c>.resx</c> не оставит "висящую" ссылку
/// <see cref="nameof"/> в коде.
/// </summary>
[TestFixture]
public class ResourceKeyConsistencyTests
{
    /// <summary>
    /// Находит корень решения, поднимаясь вверх от выходной директории тестов,
    /// пока не встретит файл <c>LibApp.sln</c>.
    /// </summary>
    private static string SolutionDir
    {
        get
        {
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "LibApp.sln")))
                dir = dir.Parent;
            return dir?.FullName
                ?? throw new InvalidOperationException("Не найден файл LibApp.sln при подъёме по дереву директорий.");
        }
    }

    /// <summary>Загружает все ключи <c>data</c> из <c>.resx</c> файла.</summary>
    private static HashSet<string> LoadResxKeys(string resxPath)
    {
        var doc = XDocument.Load(resxPath);
        return doc.Root!
            .Elements("data")
            .Select(e => e.Attribute("name")!.Value)
            .ToHashSet(StringComparer.Ordinal);
    }

    [Test]
    public void EmailMessageKeys_AllMembersHaveResource()
    {
        // Arrange
        var resxPath = Path.Combine(SolutionDir, "Application", "Resources", "EmailMessages.resx");
        var resxKeys = LoadResxKeys(resxPath);

        // Act & Assert
        foreach (var key in Enum.GetNames<EmailMessageKeys>())
        {
            Assert.That(resxKeys, Contains.Item(key),
                $"Ключ EmailMessageKeys.{key} не найден в EmailMessages.resx");
        }
    }

    [Test]
    public void SharedResourceKeys_AllMembersHaveResource()
    {
        // Arrange
        var resxPath = Path.Combine(SolutionDir, "BlazorWeb", "BlazorWeb.Client", "Resources", "SharedResources.resx");
        var resxKeys = LoadResxKeys(resxPath);

        // Act & Assert
        foreach (var name in Enum.GetNames<SharedResourceKeys>())
        {
            // В enum ключи с точкой записаны с нижним подчёркиванием (UserBorrows_Column_Book),
            // в resx — с точкой (UserBorrows.Column.Book).
            var resxKey = name.Replace('_', '.');
            Assert.That(resxKeys, Contains.Item(resxKey),
                $"Ключ SharedResourceKeys.{name} (resx: {resxKey}) не найден в SharedResources.resx");
        }
    }
}
