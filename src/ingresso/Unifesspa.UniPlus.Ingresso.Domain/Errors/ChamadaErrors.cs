namespace Unifesspa.UniPlus.Ingresso.Domain.Errors;

using Unifesspa.UniPlus.Kernel.Results;

/// <summary>Recusas sobre a chamada que mais de uma operação devolve.</summary>
public static class ChamadaErrors
{
    public static DomainError NaoEncontrada() => new(ChamadaErrorCodes.NaoEncontrada, "Confira a chamada desta fase.");

    public static DomainError SemPermissaoParaPublicar(string permissao) => new(
        ChamadaErrorCodes.SemPermissaoParaPublicar,
        $"Para publicar a chamada falta a permissão «{permissao}» na unidade responsável pela fase.");

    public static DomainError FaseSemChamadas() => new(
        ChamadaErrorCodes.FaseSemChamadas, "Escolha uma fase do edital organizada em chamadas.");

    public static DomainError NumeroJaUsado() => new(
        ChamadaErrorCodes.NumeroJaUsado, "Confira o número da próxima chamada desta fase.");

    public static DomainError ClassificacaoNaoPublicada() => new(
        ChamadaErrorCodes.ClassificacaoNaoPublicada,
        "Publique o resultado definitivo do processo antes de montar a lista de convocados.");

    public static DomainError ClassificacaoSemCalculo() => new(
        ChamadaErrorCodes.ClassificacaoSemCalculo,
        "O resultado definitivo publicado não tem o cálculo da classificação ligado a ele, e sem o cálculo não há de onde "
        + "montar a lista de convocados.");

    public static DomainError ListaDeEsperaIndisponivel() => new(
        ChamadaErrorCodes.ListaDeEsperaIndisponivel,
        "Esta chamada depende da lista de espera, e o sistema ainda não monta chamadas com lista de espera.");

    public static DomainError CursoNaoEncontrado() => new(
        ChamadaErrorCodes.CursoNaoEncontrado, "Escolha um dos cursos que a proposta da chamada traz.");

    public static DomainError PropostaMudou() => new(
        ChamadaErrorCodes.PropostaMudou,
        "A lista de convocados mudou desde a consulta. Consulte a proposta outra vez antes de publicar.");

    public static DomainError SemClassificadoNasVagas() => new(
        ChamadaErrorCodes.ListaVazia, "O resultado definitivo publicado não tem ninguém classificado nas vagas.");
}
