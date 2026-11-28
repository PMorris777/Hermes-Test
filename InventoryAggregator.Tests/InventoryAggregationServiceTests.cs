using InventoryAggregator.Models;
using InventoryAggregator.Services;

namespace InventoryAggregator.Tests
{
    [TestFixture]
    public class InventoryAggregationServiceTests
    {
        private InventoryAggregationService _service = null!;

        [SetUp]
        public void Setup()
        {
            _service = new InventoryAggregationService();
        }

        [Test]
        public void AggregateRecords_EmptyInput_ReturnsEmptyList()
        {
            // Arrange
            var records = new List<Record>();

            // Act
            var result = _service.AggregateRecords(records);

            // Assert
            Assert.That(result, Is.Empty);
        }

        [Test]
        public void AggregateRecords_SingleRecord_ReturnsSingleCategory()
        {
            // Arrange
            var records = new List<Record>
            {
                new()
                {
                    Id = 1,
                    Name = "Widget A",
                    Category = "Electronics",
                    Price = 10.00m,
                    Quantity = 5,
                    LastUpdated = "2026-11-20T10:30:00Z"
                }
            };

            // Act
            var result = _service.AggregateRecords(records);

            // Assert
            Assert.That(result, Has.Count.EqualTo(1));
            Assert.That(result[0].Category, Is.EqualTo("Electronics"));
            Assert.That(result[0].AvailableRecordCount, Is.EqualTo(1));
            Assert.That(result[0].TotalInventoryValue, Is.EqualTo(50.00m));
        }

        [Test]
        public void AggregateRecords_MultipleCategories_GroupedCorrectly()
        {
            // Arrange
            var records = new List<Record>
            {
                new()
                {
                    Id = 1,
                    Name = "Widget A",
                    Category = "Electronics",
                    Price = 10.00m,
                    Quantity = 2,
                    LastUpdated = "2026-11-20T10:30:00Z"
                },
                new()
                {
                    Id = 2,
                    Name = "Widget B",
                    Category = "Electronics",
                    Price = 20.00m,
                    Quantity = 3,
                    LastUpdated = "2026-11-21T10:30:00Z"
                },
                new()
                {
                    Id = 3,
                    Name = "Tool C",
                    Category = "Tools",
                    Price = 15.00m,
                    Quantity = 1,
                    LastUpdated = "2026-11-19T10:30:00Z"
                }
            };

            // Act
            var result = _service.AggregateRecords(records);

            // Assert
            Assert.That(result, Has.Count.EqualTo(2));

            var electronicsCategory = result.FirstOrDefault(c => c.Category == "Electronics");
            Assert.That(electronicsCategory, Is.Not.Null);
            Assert.That(electronicsCategory!.AvailableRecordCount, Is.EqualTo(2));
            Assert.That(electronicsCategory.TotalInventoryValue, Is.EqualTo(80.00m)); // (10*2) + (20*3)

            var toolsCategory = result.FirstOrDefault(c => c.Category == "Tools");
            Assert.That(toolsCategory, Is.Not.Null);
            Assert.That(toolsCategory!.AvailableRecordCount, Is.EqualTo(1));
            Assert.That(toolsCategory.TotalInventoryValue, Is.EqualTo(15.00m)); // 15*1
        }

        [Test]
        public void AggregateRecords_ZeroQuantity_ExcludedFromResults()
        {
            // Arrange
            var records = new List<Record>
            {
                new()
                {
                    Id = 1,
                    Name = "Widget A",
                    Category = "Electronics",
                    Price = 10.00m,
                    Quantity = 5,
                    LastUpdated = "2026-11-20T10:30:00Z"
                },
                new()
                {
                    Id = 2,
                    Name = "Widget B",
                    Category = "Electronics",
                    Price = 20.00m,
                    Quantity = 0,
                    LastUpdated = "2026-11-21T10:30:00Z"
                }
            };

            // Act
            var result = _service.AggregateRecords(records);

            // Assert
            Assert.That(result, Has.Count.EqualTo(1));
            Assert.That(result[0].AvailableRecordCount, Is.EqualTo(1));
            Assert.That(result[0].TotalInventoryValue, Is.EqualTo(50.00m));
        }

        [Test]
        public void AggregateRecords_AllZeroQuantities_ReturnsEmptyList()
        {
            // Arrange
            var records = new List<Record>
            {
                new()
                {
                    Id = 1,
                    Name = "Widget A",
                    Category = "Electronics",
                    Price = 10.00m,
                    Quantity = 0,
                    LastUpdated = "2026-11-20T10:30:00Z"
                },
                new()
                {
                    Id = 2,
                    Name = "Widget B",
                    Category = "Electronics",
                    Price = 20.00m,
                    Quantity = 0,
                    LastUpdated = "2026-11-21T10:30:00Z"
                }
            };

            // Act
            var result = _service.AggregateRecords(records);

            // Assert
            Assert.That(result, Is.Empty);
        }

        [Test]
        public void AggregateRecords_TotalInventoryValue_CalculatedCorrectly()
        {
            // Arrange
            var records = new List<Record>
            {
                new()
                {
                    Id = 1,
                    Name = "Item 1",
                    Category = "Category",
                    Price = 5.50m,
                    Quantity = 10,
                    LastUpdated = "2026-11-20T10:30:00Z"
                },
                new()
                {
                    Id = 2,
                    Name = "Item 2",
                    Category = "Category",
                    Price = 2.25m,
                    Quantity = 8,
                    LastUpdated = "2026-11-21T10:30:00Z"
                }
            };

            // Act
            var result = _service.AggregateRecords(records);

            // Assert
            var expectedTotal = (5.50m * 10) + (2.25m * 8);
            Assert.That(result[0].TotalInventoryValue, Is.EqualTo(expectedTotal));
            Assert.That(result[0].TotalInventoryValue, Is.EqualTo(73.00m));
        }

        [Test]
        public void AggregateRecords_MostRecentlyUpdated_SelectsCorrectRecord()
        {
            // Arrange
            var records = new List<Record>
            {
                new()
                {
                    Id = 1,
                    Name = "Widget A",
                    Category = "Electronics",
                    Price = 10.00m,
                    Quantity = 1,
                    LastUpdated = "2026-11-19T10:30:00Z"
                },
                new()
                {
                    Id = 2,
                    Name = "Widget B",
                    Category = "Electronics",
                    Price = 20.00m,
                    Quantity = 1,
                    LastUpdated = "2026-11-21T15:45:30Z"
                },
                new()
                {
                    Id = 3,
                    Name = "Widget C",
                    Category = "Electronics",
                    Price = 15.00m,
                    Quantity = 1,
                    LastUpdated = "2026-11-20T12:00:00Z"
                }
            };

            // Act
            var result = _service.AggregateRecords(records);

            // Assert
            var mostRecent = result[0].MostRecentlyUpdated;
            Assert.That(mostRecent, Is.Not.Null);
            Assert.That(mostRecent!.RecordId, Is.EqualTo(2));
            Assert.That(mostRecent.Name, Is.EqualTo("Widget B"));
            Assert.That(mostRecent.LastUpdated, Is.EqualTo("2026-11-21T15:45:30Z"));
        }

        [Test]
        public void AggregateRecords_MixedQuantities_OnlyPositiveContribute()
        {
            // Arrange
            var records = new List<Record>
            {
                new()
                {
                    Id = 1,
                    Name = "Item 1",
                    Category = "Category",
                    Price = 100m,
                    Quantity = 5,
                    LastUpdated = "2026-11-20T10:30:00Z"
                },
                new()
                {
                    Id = 2,
                    Name = "Item 2",
                    Category = "Category",
                    Price = 50m,
                    Quantity = 0,
                    LastUpdated = "2026-11-21T10:30:00Z"
                },
                new()
                {
                    Id = 3,
                    Name = "Item 3",
                    Category = "Category",
                    Price = 25m,
                    Quantity = 2,
                    LastUpdated = "2026-11-22T10:30:00Z"
                }
            };

            // Act
            var result = _service.AggregateRecords(records);

            // Assert
            Assert.That(result, Has.Count.EqualTo(1));
            Assert.That(result[0].AvailableRecordCount, Is.EqualTo(2)); // Only 2 items with quantity > 0
            Assert.That(result[0].TotalInventoryValue, Is.EqualTo(550m)); // (100*5) + (25*2)
        }

        [Test]
        public void AggregateRecords_CategoriesSorted_Alphabetically()
        {
            // Arrange
            var records = new List<Record>
            {
                new()
                {
                    Id = 1,
                    Name = "Widget",
                    Category = "Zebra",
                    Price = 1m,
                    Quantity = 1,
                    LastUpdated = "2026-11-20T10:30:00Z"
                },
                new()
                {
                    Id = 2,
                    Name = "Tool",
                    Category = "Alpha",
                    Price = 1m,
                    Quantity = 1,
                    LastUpdated = "2026-11-20T10:30:00Z"
                },
                new()
                {
                    Id = 3,
                    Name = "Device",
                    Category = "Beta",
                    Price = 1m,
                    Quantity = 1,
                    LastUpdated = "2026-11-20T10:30:00Z"
                }
            };

            // Act
            var result = _service.AggregateRecords(records);

            // Assert
            Assert.That(result, Has.Count.EqualTo(3));
            Assert.That(result[0].Category, Is.EqualTo("Alpha"));
            Assert.That(result[1].Category, Is.EqualTo("Beta"));
            Assert.That(result[2].Category, Is.EqualTo("Zebra"));
        }

        [Test]
        public void AggregateRecords_DecimalPrecision_PreservedInCalculations()
        {
            // Arrange
            var records = new List<Record>
            {
                new()
                {
                    Id = 1,
                    Name = "Item",
                    Category = "Cat",
                    Price = 0.01m,
                    Quantity = 3,
                    LastUpdated = "2026-11-20T10:30:00Z"
                }
            };

            // Act
            var result = _service.AggregateRecords(records);

            // Assert
            Assert.That(result[0].TotalInventoryValue, Is.EqualTo(0.03m));
        }
    }
}
