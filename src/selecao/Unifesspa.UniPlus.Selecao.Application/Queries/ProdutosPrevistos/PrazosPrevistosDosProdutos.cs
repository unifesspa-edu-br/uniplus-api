namespace Unifesspa.UniPlus.Selecao.Application.Queries.ProdutosPrevistos;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.AtosDoProcesso;
using Unifesspa.UniPlus.Selecao.Application.DTOs.ResultadoDaChamada;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Calcula os prazos dos resultados ainda não publicados no ciclo vigente.</summary>
internal static class PrazosPrevistosDosProdutos
{
    internal static Result<IReadOnlyDictionary<Guid, PrazoPrevistoDoRecursoDto>> Calcular(
        LeituraDosProdutosPrevistos leitura, AlcanceDasPublicacoes alcance, CalculoDoPrazoDeRecurso calculo, DateTimeOffset instante)
    {
        Dictionary<Guid, PrazoPrevistoDoRecursoDto> previstos = [];
        foreach (ProjecaoDosProdutosPrevistos.Declarado produto in ProjecaoDosProdutosPrevistos.DeclaradosAlcancados(leitura.Vigente.Configuracao, alcance))
        {
            Result<PrazoPrevistoDoRecursoDto?> prazo = CalcularDoProduto(leitura, produto, calculo, instante);
            if (prazo.IsFailure) return Result<IReadOnlyDictionary<Guid, PrazoPrevistoDoRecursoDto>>.Failure(prazo.Error!);
            if (prazo.Value is { } previsto) previstos.Add(produto.Id, previsto);
        }

        return Result<IReadOnlyDictionary<Guid, PrazoPrevistoDoRecursoDto>>.Success(previstos);
    }

    private static Result<PrazoPrevistoDoRecursoDto?> CalcularDoProduto(
        LeituraDosProdutosPrevistos leitura, ProjecaoDosProdutosPrevistos.Declarado produto, CalculoDoPrazoDeRecurso calculo, DateTimeOffset instante)
    {
        if (produto.Papel != PapelDaPublicacaoPrevista.Preliminar || leitura.Ciclos.CicloVigenteDe(OcorrenciaDaPublicacao.DoItem(produto.Item.Chave)).EstaPublicado)
            return Result<PrazoPrevistoDoRecursoDto?>.Success(null);

        Result<PrazoAAbrir?> prazo = calculo.Calcular(leitura.Vigente.VersaoConfiguracaoId, leitura.Vigente.Lida, produto.Id, instante);
        if (prazo.IsFailure && prazo.Error!.Code != ContagemDoPrazoDeRecursoErrorCodes.CalendarioSemCobertura)
            return Result<PrazoPrevistoDoRecursoDto?>.Failure(prazo.Error!);

        return Result<PrazoPrevistoDoRecursoDto?>.Success(prazo.Value is { } aberto
            ? new(aberto.Periodo.InicioDaAdmissao, aberto.Periodo.FimExclusivo) : null);
    }
}
