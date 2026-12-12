using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using NUnit.Framework;
using Game.Collections;

namespace Game.Tests.EditMode
{
    /// <summary>
    /// Katman: <c>Game.Tests.EditMode</c>.
    /// <c>Game.Collections</c> ve <c>Game.Simulation</c> assembly'lerini Reflection + IL taraması ile denetler:
    /// hazır koleksiyonlar (<c>Stack&lt;&gt;</c>, <c>Queue&lt;&gt;</c>, <c>LinkedList&lt;&gt;</c>, <c>PriorityQueue&lt;,&gt;</c>),
    /// hazır sıralamalar (<c>List&lt;T&gt;.Sort</c>, <c>Array.Sort</c>), <c>System.Linq</c> ve
    /// <c>UnityEngine</c>/<c>UnityEditor</c> kullanımı yasaktır.
    /// <para>
    /// Denetlenen yerler: referans verilen assembly'ler, taban tip/arayüzler, alan tipleri, metot imzaları,
    /// yerel değişken tipleri ve metot gövdelerindeki her <c>call</c>/<c>newobj</c>/<c>ldtoken</c>/<c>ldfld</c> vb.
    /// IL operand'ı (lambda ve iterator'lar için derleyici tarafından üretilen iç içe tipler dahil).
    /// </para>
    /// </summary>
    public class BannedApiTests
    {
        private static readonly string[] BannedTypeDefinitions =
        {
            "System.Collections.Generic.Stack`1",
            "System.Collections.Generic.Queue`1",
            "System.Collections.Generic.LinkedList`1",
            "System.Collections.Generic.LinkedListNode`1",
            "System.Collections.Generic.PriorityQueue`2",
        };

        private static readonly string[] BannedNamespaces =
        {
            "System.Linq",
            "UnityEngine",
            "UnityEditor",
        };

        // (bildiren tip tanımı, metot adı)
        private static readonly string[,] BannedMethods =
        {
            { "System.Collections.Generic.List`1", "Sort" },
            { "System.Array", "Sort" },
            { "System.MemoryExtensions", "Sort" },
        };

        private static readonly string[] BannedAssemblyPrefixes = { "UnityEngine", "UnityEditor" };

        private const BindingFlags AllDeclared =
            BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance |
            BindingFlags.Static | BindingFlags.DeclaredOnly;

        private static readonly OpCode[] OneByteOpCodes = new OpCode[256];
        private static readonly OpCode[] TwoByteOpCodes = new OpCode[256];

        static BannedApiTests()
        {
            foreach (FieldInfo field in typeof(OpCodes).GetFields(BindingFlags.Public | BindingFlags.Static))
            {
                if (!(field.GetValue(null) is OpCode op))
                {
                    continue;
                }

                ushort value = unchecked((ushort)op.Value);
                if (op.Size == 1)
                {
                    OneByteOpCodes[value] = op;
                }
                else
                {
                    TwoByteOpCodes[value & 0xFF] = op;
                }
            }
        }

        // ------------------------------------------------------------------ Assembly denetimleri

        [Test]
        public void CollectionsAssembly_IsLoaded()
        {
            Assert.That(typeof(ArrayStack<>).Assembly.GetName().Name, Is.EqualTo("Game.Collections"));
            Assert.That(FindLoadedAssembly("Game.Collections"), Is.Not.Null);
        }

        [TestCase("Game.Collections")]
        [TestCase("Game.Simulation")]
        public void Assembly_DoesNotUseBannedApis(string assemblyName)
        {
            Assembly assembly = FindLoadedAssembly(assemblyName);
            if (assembly == null)
            {
                // Script içermeyen bir .asmdef Unity tarafından derlenmez; denetlenecek kod yok.
                Assert.Pass($"'{assemblyName}' henüz derlenmiş kod içermiyor; denetlenecek tip yok.");
            }

            List<string> violations = ScanAssembly(assembly);
            Assert.That(violations, Is.Empty,
                $"{assemblyName} içinde yasaklı API kullanımı:\n  " + string.Join("\n  ", violations));
        }

        // ------------------------------------------------------------------ Tarayıcı öz-testleri
        // Tarayıcının gerçekten yakaladığını kanıtlar (yanlış-yeşil önlemi). Bu örnekler test
        // assembly'sinde olduğu için yasağa tabi değildir.

        [TestCase(nameof(BannedUsageSamples.UsesStack), "System.Collections.Generic.Stack`1")]
        [TestCase(nameof(BannedUsageSamples.UsesQueue), "System.Collections.Generic.Queue`1")]
        [TestCase(nameof(BannedUsageSamples.UsesLinkedList), "System.Collections.Generic.LinkedList`1")]
        [TestCase(nameof(BannedUsageSamples.UsesListSort), "List`1.Sort")]
        [TestCase(nameof(BannedUsageSamples.UsesArraySort), "System.Array.Sort")]
        [TestCase(nameof(BannedUsageSamples.UsesLinq), "System.Linq")]
        [TestCase(nameof(BannedUsageSamples.UsesUnityEngine), "UnityEngine")]
        [TestCase(nameof(BannedUsageSamples.HasStackParameter), "System.Collections.Generic.Stack`1")]
        public void Scanner_DetectsBannedUsage(string methodName, string expectedFragment)
        {
            MethodInfo method = typeof(BannedUsageSamples).GetMethod(methodName, AllDeclared);
            Assert.That(method, Is.Not.Null);

            var violations = new List<string>();
            ScanMethod(method, violations);

            Assert.That(violations.Exists(v => v.Contains(expectedFragment)), Is.True,
                $"'{expectedFragment}' bekleniyordu. Bulunanlar:\n  " + string.Join("\n  ", violations));
        }

        [Test]
        public void Scanner_DetectsBannedField()
        {
            var violations = new List<string>();
            ScanType(typeof(BannedFieldSample), violations);
            Assert.That(violations.Exists(v => v.Contains("System.Collections.Generic.Queue`1")), Is.True);
        }

        [Test]
        public void Scanner_AllowsCleanCode()
        {
            var violations = new List<string>();
            ScanMethod(typeof(BannedUsageSamples).GetMethod(nameof(BannedUsageSamples.Clean), AllDeclared), violations);
            Assert.That(violations, Is.Empty, string.Join("\n", violations));
        }

        // ------------------------------------------------------------------ Tarayıcı

        private static Assembly FindLoadedAssembly(string name)
        {
            try
            {
                return Assembly.Load(new AssemblyName(name));
            }
            catch (System.IO.FileNotFoundException)
            {
                // Script içermeyen .asmdef derlenmez; assembly yoktur.
                return null;
            }
        }

        private static List<string> ScanAssembly(Assembly assembly)
        {
            var violations = new List<string>();

            foreach (AssemblyName reference in assembly.GetReferencedAssemblies())
            {
                foreach (string prefix in BannedAssemblyPrefixes)
                {
                    if (reference.Name.StartsWith(prefix, StringComparison.Ordinal))
                    {
                        violations.Add($"[assembly referansı] {reference.Name}");
                    }
                }
            }

            Type[] types;
            try
            {
                types = assembly.GetTypes();
            }
            catch (ReflectionTypeLoadException e)
            {
                types = e.Types;
                violations.Add("[yükleme hatası] " + e.Message);
            }

            foreach (Type type in types)
            {
                if (type != null)
                {
                    ScanType(type, violations);
                }
            }

            return violations;
        }

        private static void ScanType(Type type, List<string> violations)
        {
            string where = type.FullName;

            CheckType(type.BaseType, where + " (taban tip)", violations);
            foreach (Type iface in type.GetInterfaces())
            {
                CheckType(iface, where + " (arayüz)", violations);
            }

            foreach (FieldInfo field in type.GetFields(AllDeclared))
            {
                CheckType(field.FieldType, $"{where}.{field.Name} (alan)", violations);
            }

            foreach (MethodInfo method in type.GetMethods(AllDeclared))
            {
                ScanMethod(method, violations);
            }

            foreach (ConstructorInfo ctor in type.GetConstructors(AllDeclared))
            {
                ScanMethod(ctor, violations);
            }

            foreach (Type nested in type.GetNestedTypes(AllDeclared))
            {
                ScanType(nested, violations);
            }
        }

        private static void ScanMethod(MethodBase method, List<string> violations)
        {
            string where = $"{method.DeclaringType?.FullName}.{method.Name}";

            if (method is MethodInfo info)
            {
                CheckType(info.ReturnType, where + " (dönüş tipi)", violations);
            }

            foreach (ParameterInfo parameter in method.GetParameters())
            {
                CheckType(parameter.ParameterType, $"{where} (parametre '{parameter.Name}')", violations);
            }

            MethodBody body = method.GetMethodBody();
            if (body == null)
            {
                return;
            }

            foreach (LocalVariableInfo local in body.LocalVariables)
            {
                CheckType(local.LocalType, where + " (yerel değişken)", violations);
            }

            byte[] il = body.GetILAsByteArray();
            if (il == null)
            {
                return;
            }

            Type[] typeArgs = method.DeclaringType != null && method.DeclaringType.IsGenericType
                ? method.DeclaringType.GetGenericArguments()
                : null;
            Type[] methodArgs = method.IsGenericMethod ? method.GetGenericArguments() : null;

            int pos = 0;
            while (pos < il.Length)
            {
                OpCode op;
                byte code = il[pos++];
                if (code == 0xFE)
                {
                    op = TwoByteOpCodes[il[pos++]];
                }
                else
                {
                    op = OneByteOpCodes[code];
                }

                switch (op.OperandType)
                {
                    case OperandType.InlineNone:
                        break;
                    case OperandType.ShortInlineBrTarget:
                    case OperandType.ShortInlineI:
                    case OperandType.ShortInlineVar:
                        pos += 1;
                        break;
                    case OperandType.InlineVar:
                        pos += 2;
                        break;
                    case OperandType.InlineBrTarget:
                    case OperandType.InlineI:
                    case OperandType.InlineSig:
                    case OperandType.InlineString:
                    case OperandType.ShortInlineR:
                        pos += 4;
                        break;
                    case OperandType.InlineI8:
                    case OperandType.InlineR:
                        pos += 8;
                        break;
                    case OperandType.InlineSwitch:
                        int caseCount = BitConverter.ToInt32(il, pos);
                        pos += 4 + (4 * caseCount);
                        break;
                    case OperandType.InlineField:
                    case OperandType.InlineMethod:
                    case OperandType.InlineTok:
                    case OperandType.InlineType:
                        int token = BitConverter.ToInt32(il, pos);
                        pos += 4;
                        CheckToken(method.Module, token, typeArgs, methodArgs, where, violations);
                        break;
                    default:
                        violations.Add($"[IL] {where}: bilinmeyen operand tipi {op.OperandType} (0x{code:X2})");
                        return;
                }
            }
        }

        private static void CheckToken(Module module, int token, Type[] typeArgs, Type[] methodArgs,
            string where, List<string> violations)
        {
            MemberInfo member;
            try
            {
                member = module.ResolveMember(token, typeArgs, methodArgs);
            }
            catch (Exception e)
            {
                violations.Add($"[IL] {where}: token 0x{token:X8} çözümlenemedi ({e.GetType().Name})");
                return;
            }

            switch (member)
            {
                case Type type:
                    CheckType(type, where + " (IL tip)", violations);
                    break;
                case FieldInfo field:
                    CheckType(field.DeclaringType, $"{where} (IL alan {field.Name})", violations);
                    CheckType(field.FieldType, $"{where} (IL alan {field.Name})", violations);
                    break;
                case MethodBase called:
                    CheckCalledMethod(called, where, violations);
                    break;
            }
        }

        private static void CheckCalledMethod(MethodBase called, string where, List<string> violations)
        {
            Type declaring = called.DeclaringType;
            CheckType(declaring, $"{where} → {declaring?.Name}.{called.Name}", violations);

            if (declaring != null)
            {
                string declaringName = GenericDefinitionName(declaring);
                for (int i = 0; i < BannedMethods.GetLength(0); i++)
                {
                    if (declaringName == BannedMethods[i, 0] && called.Name == BannedMethods[i, 1])
                    {
                        violations.Add($"[yasaklı metot] {where} → {declaringName}.{called.Name}");
                    }
                }
            }

            if (called.IsGenericMethod)
            {
                foreach (Type arg in called.GetGenericArguments())
                {
                    CheckType(arg, $"{where} → {called.Name}<> (generic argüman)", violations);
                }
            }
        }

        private static void CheckType(Type type, string where, List<string> violations)
        {
            if (type == null || type.IsGenericParameter)
            {
                return;
            }

            if (type.HasElementType)
            {
                CheckType(type.GetElementType(), where, violations);
                return;
            }

            if (type.IsGenericType)
            {
                foreach (Type arg in type.GetGenericArguments())
                {
                    CheckType(arg, where, violations);
                }
            }

            string definition = GenericDefinitionName(type);
            foreach (string banned in BannedTypeDefinitions)
            {
                if (definition == banned)
                {
                    violations.Add($"[yasaklı koleksiyon] {where}: {definition}");
                }
            }

            string ns = type.Namespace;
            if (ns != null)
            {
                foreach (string banned in BannedNamespaces)
                {
                    if (ns == banned || ns.StartsWith(banned + ".", StringComparison.Ordinal))
                    {
                        violations.Add($"[yasaklı namespace] {where}: {ns}.{type.Name}");
                    }
                }
            }
        }

        private static string GenericDefinitionName(Type type)
        {
            Type definition = type.IsGenericType && !type.IsGenericTypeDefinition
                ? type.GetGenericTypeDefinition()
                : type;
            return definition.FullName ?? (definition.Namespace + "." + definition.Name);
        }

        // ------------------------------------------------------------------ Öz-test örnekleri

        private static class BannedUsageSamples
        {
            public static int UsesStack()
            {
                var stack = new Stack<int>();
                stack.Push(1);
                return stack.Pop();
            }

            public static int UsesQueue()
            {
                var queue = new Queue<int>();
                queue.Enqueue(1);
                return queue.Dequeue();
            }

            public static int UsesLinkedList()
            {
                var list = new LinkedList<int>();
                list.AddLast(1);
                return list.Count;
            }

            public static void UsesListSort(List<int> list) => list.Sort();

            public static void UsesArraySort(int[] array) => Array.Sort(array);

            public static int UsesLinq(int[] array) =>
                System.Linq.Enumerable.Count(System.Linq.Enumerable.OrderBy(array, x => x));

            public static float UsesUnityEngine() => UnityEngine.Mathf.Abs(-1f);

            public static int HasStackParameter(Stack<int> stack) => 0;

            public static int Clean(int[] array)
            {
                var stack = new ArrayStack<int>(array.Length);
                for (int i = 0; i < array.Length; i++)
                {
                    stack.Push(array[i]);
                }

                return stack.Count;
            }
        }

        private sealed class BannedFieldSample
        {
#pragma warning disable 0169, 0649
            private Queue<int> _queue;
#pragma warning restore 0169, 0649
        }
    }
}
