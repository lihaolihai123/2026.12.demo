using System;
using System.IO;
using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;
using Unity.CompilationPipeline.Common.ILPostProcessing;

namespace Cd.Duel.CodeGen
{
    // 当前 MatchController 没有结算前的回调。只在 Unity 编译 Cd.Combat 时为双人 Tick
    // 接入两个同签名入口，不读写原脚本、场景或磁盘上的 DLL。移除此扩展再编译即可停用。
    public sealed class ClashPostProcessor : ILPostProcessor
    {
        public override ILPostProcessor GetInstance() => new ClashPostProcessor();
        public override bool WillProcess(ICompiledAssembly assembly) => assembly.Name == "Cd.Combat";

        public override ILPostProcessResult Process(ICompiledAssembly assembly)
        {
            if (!WillProcess(assembly)) return null;
            var input = assembly.InMemoryAssembly;
            bool symbols = input.PdbData != null && input.PdbData.Length > 0;
            using var resolver = new DefaultAssemblyResolver();
            foreach (var path in assembly.References.Select(Path.GetDirectoryName).Distinct())
                resolver.AddSearchDirectory(path);
            using var pe = new MemoryStream(input.PeData);
            using var pdb = new MemoryStream(input.PdbData ?? Array.Empty<byte>());
            using var module = ModuleDefinition.ReadModule(pe, new ReaderParameters
            {
                AssemblyResolver = resolver,
                ReadSymbols = symbols,
                SymbolStream = symbols ? pdb : null,
                SymbolReaderProvider = symbols ? new PortablePdbReaderProvider() : null
            });
            var fighter = module.GetType("Cd.Combat.Fighter");
            var tick = module.GetType("Cd.Combat.MatchController").Methods.Single(m =>
                m.Name == "Tick" && m.Parameters.Count == 2 &&
                m.Parameters.All(p => p.ParameterType.FullName == "Cd.Combat.InputFrame"));
            Connect(tick, fighter, "Advance");
            Connect(tick, fighter, "Contact");

            using var output = new MemoryStream();
            using var debug = new MemoryStream();
            module.Write(output, new WriterParameters
            {
                WriteSymbols = symbols,
                SymbolStream = symbols ? debug : null,
                SymbolWriterProvider = symbols ? new PortablePdbWriterProvider() : null
            });
            return new ILPostProcessResult(new InMemoryAssembly(output.ToArray(), debug.ToArray()));
        }

        static void Connect(MethodDefinition tick, TypeDefinition fighter, string name)
        {
            var original = fighter.Methods.Single(m => m.Name == name);
            var wrapper = fighter.Methods.Single(m => m.Name == name + "OrClash");
            var calls = tick.Body.Instructions.Where(i =>
                (i.OpCode == OpCodes.Call || i.OpCode == OpCodes.Callvirt) && i.Operand == original).ToArray();
            if (calls.Length != 2 || wrapper.IsStatic || wrapper.ReturnType.FullName != original.ReturnType.FullName ||
                !wrapper.Parameters.Select(p => p.ParameterType.FullName)
                    .SequenceEqual(original.Parameters.Select(p => p.ParameterType.FullName)))
                throw new InvalidOperationException("角力接入点已变化，请检查 MatchController.Tick 和 Fighter." + name);
            foreach (var call in calls) call.Operand = wrapper;
        }
    }
}
