using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;

namespace RoomError.Tests
{
    /// <summary>Runs every engine-independent rule check in <see cref="LogicChecks"/> as its own EditMode test.</summary>
    public class LogicTests
    {
        static IEnumerable<string> Checks() =>
            typeof(LogicChecks).GetMethods(BindingFlags.Public | BindingFlags.Static)
                .Where(m => m.GetParameters().Length == 0).Select(m => m.Name);

        [TestCaseSource(nameof(Checks))]
        public void Rule(string check)
        {
            var m = typeof(LogicChecks).GetMethod(check);
            try { m.Invoke(null, null); }
            catch (TargetInvocationException e) { Assert.Fail(e.InnerException?.Message); }
        }
    }
}
