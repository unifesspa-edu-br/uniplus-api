namespace Unifesspa.UniPlus.Selecao.Application.Commands.Rascunhos;

using Services;

using Unifesspa.UniPlus.Application.Abstractions.ArquivosEnviados;

/// <summary>Remove as chaves definitivas dos documentos do rascunho.</summary>
public sealed record RemoverArquivosDoRascunhoExcluido(IReadOnlyList<string> Chaves)
{
    /// <summary>Quanto a mensagem espera depois da exclusão antes de ser entregue.</summary>
    public static TimeSpan Atraso { get; } = PrazosDoArquivoEnviado.Envio + RemocaoDeEnviosPendentesVencidos.Tolerancia;
}
