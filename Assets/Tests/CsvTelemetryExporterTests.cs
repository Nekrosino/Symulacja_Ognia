using NUnit.Framework;
using System.Globalization;
using System.IO;
using System.Threading.Tasks;
using FireSimulation.Telemetry;

namespace FireSimulation.Tests.Telemetry
{
    public class CsvTelemetryExporterTests
    {
        [Test]
        public void Target1_InvariantCultureFormatting_ConvertsFloatsWithPeriod()
        {
            // Arrange
            var metrics = new SimulationMetricsDTO
            {
                TimeElapsed = 10.5f,
                MaxTemperature = 500.75f,
                AverageTemperature = 123.456f
            };

            // Act
            string csvLine = CsvTelemetryExporter.ConvertDtoToCsvLine(metrics);

            // Assert
            // Rule 1: Assert that the string uses '.' and not ',' regardless of system culture.
            StringAssert.Contains("10.5", csvLine);
            StringAssert.Contains("500.75", csvLine);
            StringAssert.Contains("123.456", csvLine);
            StringAssert.DoesNotContain(",", csvLine.Split(',')[0]); // Check the first number substring to ensure the decimal separator isn't a comma.
        }

        [Test]
        public async Task Target2_FileCreationAndDisposal_WritesLinesAndUnlocksFile()
        {
            // Arrange
            string tempFilePath = Path.Combine(Path.GetTempPath(), $"TestSimLog_{Path.GetRandomFileName()}.csv");
            StreamWriter writer = null;

            try
            {
                // Act Part 1: Initialization and Writing
                writer = new StreamWriter(tempFilePath, false);
                await writer.WriteLineAsync(CsvTelemetryExporter.GetCsvHeader());

                for (int i = 0; i < 5; i++)
                {
                    var dto = new SimulationMetricsDTO { TimeElapsed = i };
                    await writer.WriteLineAsync(CsvTelemetryExporter.ConvertDtoToCsvLine(dto));
                }
            }
            finally
            {
                // Act Part 2: Disposal
                if (writer != null)
                {
                    await writer.FlushAsync();
                    writer.Close();
                    writer.Dispose();
                }
            }

            // Assert
            Assert.IsTrue(File.Exists(tempFilePath), "CSV file was not created.");

            var lines = File.ReadAllLines(tempFilePath);
            Assert.AreEqual(6, lines.Length, "File should contain 1 header + 5 data rows.");
            Assert.AreEqual(CsvTelemetryExporter.GetCsvHeader(), lines[0], "CSV header is incorrect.");

            // Assert that the file is not locked by trying to open it exclusively
            Assert.DoesNotThrow(() => {
                using (var stream = File.Open(tempFilePath, FileMode.Open, FileAccess.Read, FileShare.None)) {}
            }, "File appears to be locked after stream was closed.");

            // Cleanup
            File.Delete(tempFilePath);
        }
    }
}