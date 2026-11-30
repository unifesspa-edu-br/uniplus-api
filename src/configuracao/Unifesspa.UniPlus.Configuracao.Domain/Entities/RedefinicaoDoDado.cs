namespace Unifesspa.UniPlus.Configuracao.Domain.Entities;

using Unifesspa.UniPlus.Configuracao.Domain.Services;
using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>
/// A alteração da definição do dado: a do administrador propõe os eixos (<see cref="ConferenciaDaRedefinicaoDoDado"/>),
/// aplica e desfaz quando há recusa; a do dado de sistema só troca a proteção de dados. O dado só muda
/// por <see cref="DadoCandidato.AplicarEixos"/> e <see cref="DadoCandidato.AplicarProtecao"/>.
/// </summary>
internal static class RedefinicaoDoDado
{
    internal static Result DoAdministrador(DadoCandidato dado, DefinicaoDoDado definicao, CatalogoDeDados catalogo)
    {
        ProtecaoDeDados protecaoAnterior = dado.Protecao;
        EixosDaDefinicao anteriores = dado.Eixos;
        List<FieldError> erros = ErrosDaProposta(dado, new ConferenciaDaRedefinicaoDoDado(definicao, dado).Propor(), catalogo);
        if (erros.Count > 0)
        {
            dado.AplicarEixos(anteriores);
            return Result.ValidationFailure(erros);
        }

        dado.Aprovacao.AoEditarItem(dado.Protecao != protecaoAnterior);
        return Result.Success();
    }

    internal static Result DoDadoDeSistema(DadoCandidato dado, DefinicaoDoDado definicao, CatalogoDeDados catalogo)
    {
        if (RedefinicaoDoDadoDeSistema.Recusa(definicao, dado.Eixos) is { } recusa)
        {
            return recusa;
        }

        ProtecaoDeDados anterior = dado.Protecao;
        Result troca = TrocaDaProtecaoDoDado.Trocar(dado, definicao.ClassificacaoProtecao, definicao.FinalidadeTratamento, definicao.HipoteseLegal, catalogo);
        if (troca.IsFailure)
        {
            return troca;
        }

        dado.Aprovacao.AoEditarItem(dado.Protecao != anterior);
        return Result.Success();
    }

    private static List<FieldError> ErrosDaProposta(DadoCandidato dado, PropostaDaRedefinicao proposta, CatalogoDeDados catalogo) =>
    [
        .. proposta.Erros,
        .. ConferenciaDasDependenciasDoDado.NovasRecusas(
            dado, catalogo, () => dado.AplicarEixos(proposta.Propostos), proposta.PontoValido, proposta.ProtecaoValida),
    ];
}
