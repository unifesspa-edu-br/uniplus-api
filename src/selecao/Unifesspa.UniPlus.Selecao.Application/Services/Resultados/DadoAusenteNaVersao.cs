namespace Unifesspa.UniPlus.Selecao.Application.Services.Resultados;

/// <summary>O defeito de um resultado que cita um dado que a versão publicada não tem.</summary>
internal static class DadoAusenteNaVersao
{
    // A mensagem vai ao log: a modalidade, o motivo e o texto do parecer dizem respeito à pessoa e ficam de fora.
    public static InvalidOperationException Erro(Guid versaoConfiguracaoId, string dadoAusente) =>
        new($"O resultado da classificação cita um dado que a versão {versaoConfiguracaoId} da configuração não tem: {dadoAusente}.");
}
