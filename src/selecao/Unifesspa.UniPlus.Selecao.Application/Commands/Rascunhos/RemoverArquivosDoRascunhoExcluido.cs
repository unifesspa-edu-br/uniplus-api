namespace Unifesspa.UniPlus.Selecao.Application.Commands.Rascunhos;

using Services;

using Unifesspa.UniPlus.Application.Abstractions.ArquivosEnviados;

/// <summary>Remove as chaves definitivas dos documentos e as chaves dos modelos do rascunho.</summary>
public sealed record RemoverArquivosDoRascunhoExcluido(IReadOnlyList<string> Chaves, IReadOnlyList<string>? ChavesDosModelos = null)
{
    /// <summary>Quanto a mensagem espera depois da exclusão antes de ser entregue.</summary>
    public static TimeSpan Atraso { get; } = PrazosDoArquivoEnviado.Envio + RemocaoDeEnviosPendentesVencidos.Tolerancia;
}
