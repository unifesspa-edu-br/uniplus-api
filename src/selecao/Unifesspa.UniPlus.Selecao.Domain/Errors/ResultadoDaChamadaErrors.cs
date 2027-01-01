namespace Unifesspa.UniPlus.Selecao.Domain.Errors;

using System.Globalization;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.Services;

/// <summary>As recusas do resultado preliminar consolidado por chamada, com o texto que a pessoa lê.</summary>
public static class ResultadoDaChamadaErrors
{
    /// <summary>A recusa única de quem não alcança o resultado: não diz qual parte do pedido não existe nem se falta permissão.</summary>
    public static DomainError NaoEncontrado() => new(ResultadoDaChamadaErrorCodes.NaoEncontrado,
        "Não há resultado preliminar para esta chamada, ou você não tem acesso a ele.");

    public static DomainError CorrecaoNaoDisponivel() => new(ResultadoDaChamadaErrorCodes.CorrecaoNaoDisponivel,
        "O resultado desta chamada já foi publicado. Para corrigir só um erro do documento, publique de novo o item e indique o ato corrigido.");

    public static DomainError EnvioEmAberto(DateTimeOffset fimDoEnvio, TimeZoneInfo fuso) => new(ResultadoDaChamadaErrorCodes.EnvioEmAberto,
        $"O resultado só pode ser publicado depois de {FormatacaoDeInstante.Formatar(fimDoEnvio, fuso)}, quando termina o envio.");

    public static DomainError EncaminhamentoPendente(int convocados) => new(ResultadoDaChamadaErrorCodes.EncaminhamentoPendente,
        convocados == 1
            ? "1 convocado está sem banca neste resultado ou ainda não foi a todas as devidas."
            : string.Create(
                CultureInfo.InvariantCulture, $"{convocados} convocados estão sem banca neste resultado ou ainda não foram a todas as devidas."));

    public static DomainError AvaliacaoPendente(int avaliacoes) => new(ResultadoDaChamadaErrorCodes.AvaliacaoPendente,
        (avaliacoes == 1 ? "Falta 1 avaliação." : string.Create(CultureInfo.InvariantCulture, $"Faltam {avaliacoes} avaliações."))
            + " Conclua os pareceres nas bancas e confira de novo.");

    public static DomainError JaPublicado() => new(AtoDoProcessoErrorCodes.ProdutoJaPublicado,
        "O resultado desta chamada já foi publicado. Erro no documento, sem mudar resultado, corrige-se por errata ou retificação do ato.");

    // O código é o do cálculo do prazo; o texto é outro porque a chamada segue a versão que fixou, e retificar o edital não a muda.
    public static DomainError CalendarioSemCobertura() => new(ContagemDoPrazoDeRecursoErrorCodes.CalendarioSemCobertura,
        "O calendário da versão do edital que esta chamada segue não cobre todo o prazo de recurso. Retificar o edital não muda a versão "
        + "desta chamada.");
}
