namespace Unifesspa.UniPlus.Configuracao.Domain.Entities;

using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Configuracao.Domain.Services;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Services;

using static Unifesspa.UniPlus.Configuracao.Domain.Entities.CriacaoDoDado;

/// <summary>
/// O que depende do dado continuar valendo depois de uma alteração: o agregado contra o seu dado de
/// membro e o derivado por regra contra as suas regras padrão. Só a recusa que a alteração causa
/// conta: a que já existia antes dela não a trava (ADR-0125).
/// </summary>
internal static class ConferenciaDasDependenciasDoDado
{
    /// <summary>
    /// As recusas que <paramref name="aplicar"/> causa no que depende de <paramref name="dado"/>: confere
    /// antes, aplica e confere depois. O que confere de cada eixo só vale com o eixo válido.
    /// </summary>
    internal static List<FieldError> NovasRecusas(
        DadoCandidato dado, CatalogoDeDados catalogo, Action aplicar, bool pontoValido, bool protecaoValida)
    {
        List<FieldError> antes = [.. Conferir(dado, catalogo, pontoValido: true, protecaoValida: true)];
        aplicar();
        return DiferencaDeRecusas.Novas(Conferir(dado, catalogo, pontoValido, protecaoValida), antes);
    }

    internal static List<FieldError> NovasRecusas(DadoCandidato dado, CatalogoDeDados catalogo, Action aplicar) =>
        NovasRecusas(dado, catalogo, aplicar, pontoValido: true, protecaoValida: true);

    private static IEnumerable<FieldError> Conferir(DadoCandidato dado, CatalogoDeDados catalogo, bool pontoValido, bool protecaoValida) =>
        dado.DadoDeMembroAgregado is not null
            ? ContraOMembro(dado, catalogo, pontoValido, protecaoValida)
            : ContraAsRegrasPadrao(dado, catalogo, pontoValido, protecaoValida);

    private static IEnumerable<FieldError> ContraOMembro(DadoCandidato agregado, CatalogoDeDados catalogo, bool pontoValido, bool protecaoValida)
    {
        DadoCandidato? membro = catalogo.Dados.FirstOrDefault(f => string.Equals(f.Codigo, agregado.DadoDeMembroAgregado, StringComparison.Ordinal));
        if (membro is null || !(pontoValido || protecaoValida))
        {
            return [];
        }

        List<FieldError> contraOMembro = [];
        ConferirContraOMembro(contraOMembro, membro, agregado.PontoResolucao, agregado.ClassificacaoProtecao, catalogo);
        return contraOMembro.Where(e => e.Field == "pontoResolucao" ? pontoValido : protecaoValida);
    }

    // As regras padrão são as do dado, e a mudança de domínio, de ponto de resolução ou de proteção
    // pode deixá-las sem valer. A recusa vai no eixo que a causou, não na regra.
    private static IEnumerable<FieldError> ContraAsRegrasPadrao(DadoCandidato derivado, CatalogoDeDados catalogo, bool pontoValido, bool protecaoValida)
    {
        if (!derivado.DerivadoPorRegra || derivado.RegrasPadrao.Count == 0)
        {
            return [];
        }

        Result regras = ValidadorRegrasPadrao.Validar(derivado, RegraPadraoLida.DasGravadas(derivado.RegrasPadrao), catalogo);
        return regras.Errors.Select(static e => NoEixoQueCausou(e)).Where(e => ComEixoValido(e, pontoValido, protecaoValida));
    }

    private static FieldError NoEixoQueCausou(FieldError recusa) => recusa.Error.Code switch
    {
        DadoCandidatoErrorCodes.ClassificacaoAbaixoDaDependencia => recusa with { Field = "classificacaoProtecao" },
        DadoCandidatoErrorCodes.PontoResolucaoAnteriorADependencia => recusa with { Field = "pontoResolucao" },
        _ => recusa with { Field = "dominio" },
    };

    private static bool ComEixoValido(FieldError recusa, bool pontoValido, bool protecaoValida) => recusa.Field switch
    {
        "classificacaoProtecao" => protecaoValida,
        "pontoResolucao" => pontoValido,
        _ => true,
    };
}
