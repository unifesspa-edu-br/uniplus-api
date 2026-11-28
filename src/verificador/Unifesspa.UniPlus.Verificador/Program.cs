using Unifesspa.UniPlus.Kernel.Tempo;
using Unifesspa.UniPlus.Verificador.Hosting;

await ComposicaoDoVerificador.Construir(args, RelogioEmMicrossegundos.DoSistema).RunAsync().ConfigureAwait(false);
