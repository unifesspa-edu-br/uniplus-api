using Unifesspa.UniPlus.Kernel.Tempo;
using Unifesspa.UniPlus.Verificador.Hosting;
using Unifesspa.UniPlus.Verificador.Pdf;

// O processo de leitura é este mesmo executável, sem montar o serviço.
if (args is [LeituraDaSenhaDoPdf.Comando, string caminho])
{
    return LeituraDaSenhaDoPdf.Conferir(caminho);
}

await ComposicaoDoVerificador.Construir(args, RelogioEmMicrossegundos.DoSistema).RunAsync().ConfigureAwait(false);
return 0;
