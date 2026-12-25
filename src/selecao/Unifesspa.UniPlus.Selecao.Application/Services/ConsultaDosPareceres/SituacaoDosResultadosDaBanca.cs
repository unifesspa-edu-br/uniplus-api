namespace Unifesspa.UniPlus.Selecao.Application.Services.ConsultaDosPareceres;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.DTOs.PareceresDaClassificacao;
using Unifesspa.UniPlus.Selecao.Application.Queries.ProdutosPrevistos;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.ClassificacaoPelaBanca;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Monta, para cada resultado da classificação que a fase publica, a situação do cálculo e dos pareceres.</summary>
/// <remarks>Não confere se os dados das inscrições mudaram depois do cálculo: o registro do parecer também não confere.</remarks>
internal sealed class SituacaoDosResultadosDaBanca(LeituraDaOcorrenciaDoItem ocorrencias,
    ILeitorDoUltimoCalculoDaClassificacao ultimos, IMotivoDeDecisaoDoProcessoRepository motivos, SituacaoDosPareceresDoCalculo pareceres)
{
    internal async Task<Result<IReadOnlyList<SituacaoDosPareceresDto>>> ListarAsync(Guid processoSeletivoId, AtoAutorizadoDaBanca ato,
        ConfiguracaoVigente versao, CancellationToken ct)
    {
        IReadOnlyList<MotivoDeDecisaoDoProcesso> oferecidos = await motivos.ListarDaVersaoPublicadaAsync(
            processoSeletivoId, versao.NumeroDaVersao, ct).ConfigureAwait(false) ?? [];
        List<SituacaoDosPareceresDto> resultados = [];
        foreach (ResultadoDaFase resultado in DaFase(ato, versao))
        {
            Result<SituacaoDosPareceresDto> situado = await SituarAsync(
                processoSeletivoId, resultado, ato, versao, oferecidos, ct).ConfigureAwait(false);
            if (situado.IsFailure) return Result<IReadOnlyList<SituacaoDosPareceresDto>>.Failure(situado.Error!);
            resultados.Add(situado.Value!);
        }
        return Result<IReadOnlyList<SituacaoDosPareceresDto>>.Success(resultados);
    }

    private static IEnumerable<ResultadoDaFase> DaFase(AtoAutorizadoDaBanca ato, ConfiguracaoVigente versao)
    {
        foreach (ProjecaoDosProdutosPrevistos.Declarado item in ProjecaoDosProdutosPrevistos.Declarados(versao.Configuracao)
            .Where(static item => item.DecideClassificacao).OrderBy(static item => item.Papel))
        {
            if (LugaresDaClassificacaoNaFase.DoItem(item.Item.Chave, ato.TipoFaseOrigemId, versao.Configuracao) is { } lugar)
                yield return new(item.Id, item.Papel!.Value, lugar);
        }
    }

    private async Task<Result<SituacaoDosPareceresDto>> SituarAsync(Guid processoSeletivoId, ResultadoDaFase resultado, AtoAutorizadoDaBanca ato,
        ConfiguracaoVigente versao, IReadOnlyList<MotivoDeDecisaoDoProcesso> oferecidos, CancellationToken ct)
    {
        Result<OcorrenciaDoItemDoEdital> ocorrencia = await ocorrencias.LerAsync(processoSeletivoId, resultado.ProdutoId, versao, ct).ConfigureAwait(false);
        if (ocorrencia.IsFailure) return Result<SituacaoDosPareceresDto>.Failure(ocorrencia.Error!);
        Result<bool> publicado = await ocorrencias.JaPublicadoAsync(processoSeletivoId, resultado.ProdutoId, versao, ct).ConfigureAwait(false);
        if (publicado.IsFailure) return Result<SituacaoDosPareceresDto>.Failure(publicado.Error!);
        UltimoCalculoDaClassificacao? ultimo = await ultimos.LerAsync(ocorrencia.Value!, ct).ConfigureAwait(false);
        PareceresDoCalculo? doCalculo = ultimo is null
            ? null
            : await pareceres.ObterAsync(processoSeletivoId, ultimo.Id, ato, versao, publicado.Value, ct).ConfigureAwait(false);
        return Result<SituacaoDosPareceresDto>.Success(Montar(resultado, publicado.Value, ultimo, doCalculo, oferecidos));
    }

    private static SituacaoDosPareceresDto Montar(ResultadoDaFase resultado, bool publicado,
        UltimoCalculoDaClassificacao? ultimo, PareceresDoCalculo? doCalculo, IReadOnlyList<MotivoDeDecisaoDoProcesso> oferecidos) => new(
            resultado.ProdutoId, resultado.Nome, CodigoComRotulo<SituacaoDaClassificacaoDoItem>.De(Situacao(ultimo)),
            ultimo is null ? null : new(ultimo.Id, ultimo.NumeroDoCalculo, ultimo.CalculadoEm), publicado,
            doCalculo is { Recusa: null }, doCalculo?.Recusa is { } recusa ? new(recusa.Code, recusa.Message) : null,
            doCalculo is { RecusaDoApontamento: null },
            doCalculo?.RecusaDoApontamento is { } doApontamento ? new(doApontamento.Code, doApontamento.Message) : null,
            doCalculo?.Totais, doCalculo?.Grupos ?? [],
            [.. oferecidos.Where(motivo => motivo.Tipo == TipoMotivoDeDecisao.Classificacao && motivo.Lugar == resultado.Lugar)
                .OrderBy(static motivo => motivo.Sentido).ThenBy(static motivo => motivo.Descricao, StringComparer.CurrentCulture)
                .Select(DetalheDasInscricoesDaBanca.Motivo)]);

    // Sem conferir as inscrições não se sabe se algo impede calcular.
    private static SituacaoDaClassificacaoDoItem Situacao(UltimoCalculoDaClassificacao? ultimo) =>
        ultimo is null ? SituacaoDaClassificacaoDoItem.NaoCalculada : ConsultaDaSituacaoDoCalculo.Situacao(ultimo.Situacao);

    private sealed record ResultadoDaFase(Guid ProdutoId, PapelDaPublicacaoPrevista Papel, LugarDaDecisao Lugar)
    {
        internal string Nome => Papel == PapelDaPublicacaoPrevista.Preliminar
            ? "Resultado preliminar da classificação"
            : "Resultado definitivo da classificação";
    }
}
