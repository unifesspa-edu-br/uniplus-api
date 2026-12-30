namespace Unifesspa.UniPlus.Selecao.Application.Services.MotivoDaEliminacao;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ClassificacaoDasInscricoes;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.DocumentosDoResultado;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

internal sealed record MotivoRepetido(Guid ParecerId, EliminacaoPorParecer EliminacaoPorParecer);
internal sealed record MotivosRepetidos(Dictionary<Guid, MotivoRepetido> Inscricoes, Guid? VersaoConfiguracaoId);

internal sealed class MotivosDoPreliminar(
    PreliminarDeOrigem origem, IPublicacoesDoCalculoRepository publicacoes, ILeitorDoCalculoDasInscricoes calculos,
    ConfiguracaoVigenteDoProcesso configuracoes, IPareceresDaClassificacaoRepository pareceres, IMotivoDeDecisaoDoProcessoRepository motivos)
{
    internal async Task<Result<MotivosRepetidos>> LerAsync(
        OcorrenciaDoItemDoEdital item, CalculoDaClassificacao definitivo, ConfiguracaoVigente versao,
        DateTimeOffset? publicadoEm, CancellationToken cancellationToken)
    {
        Guid[] ids = [.. definitivo.Inscricoes.Where(static inscricao => inscricao.Sentido == SentidoDoMotivo.Desfavoravel)
            .Select(static inscricao => inscricao.InscricaoId)];
        if (ids.Length == 0) { return Vazio(); }
        Result<AtoPreliminar> ato = await origem.LerAsync(item, versao, publicadoEm, cancellationToken).ConfigureAwait(false);
        if (ato.IsFailure) { return Result<MotivosRepetidos>.Failure(ato.Error!); }
        if (ato.Value!.Id is not { } atoId) { return Vazio(); }
        PublicacaoDoCalculo? publicacao = await publicacoes.ObterDoAtoAsync(atoId, cancellationToken).ConfigureAwait(false);
        if (publicacao is null) { return Vazio(); }
        CalculoDaClassificacao? preliminar = await calculos.LerAsync(item.ProcessoSeletivoId, publicacao.CalculoId, ids, cancellationToken).ConfigureAwait(false);
        return preliminar is null ? Vazio() : await CompararAsync(definitivo, versao, preliminar, ids, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result<MotivosRepetidos>> CompararAsync(
        CalculoDaClassificacao definitivo, ConfiguracaoVigente versao, CalculoDaClassificacao preliminar, Guid[] ids, CancellationToken cancellationToken)
    {
        Result<ConfiguracaoVigente> anterior = await configuracoes.LerDaVersaoAsync(
            preliminar.ProcessoSeletivoId, preliminar.VersaoConfiguracaoId, cancellationToken).ConfigureAwait(false);
        if (anterior.IsFailure) { return Result<MotivosRepetidos>.Failure(anterior.Error!); }
        IReadOnlyDictionary<Guid, ParecerVigenteDaClassificacao> vigentes = await pareceres
            .ObterVigentesAsync(preliminar.OcorrenciaDoItem(), ids, cancellationToken).ConfigureAwait(false);
        ParecerDaClassificacao[] iguais = [.. PareceresQueValem.Para(preliminar, vigentes.Values).Values
            .Where(parecer => parecer.Sentido == SentidoDoMotivo.Desfavoravel && Iguais(parecer.InscricaoId, preliminar, anterior.Value!, definitivo, versao))];
        if (iguais.Length == 0) { return Vazio(); }
        return await MontarAsync(preliminar, anterior.Value!, iguais, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result<MotivosRepetidos>> MontarAsync(
        CalculoDaClassificacao preliminar, ConfiguracaoVigente versao, ParecerDaClassificacao[] iguais, CancellationToken cancellationToken)
    {
        IReadOnlyList<MotivoDeDecisaoDoProcesso> publicados = await motivos.ListarDaVersaoPublicadaAsync(
            preliminar.ProcessoSeletivoId, versao.NumeroDaVersao, cancellationToken).ConfigureAwait(false) ?? [];
        LugarDaDecisao? lugar = LugarDaDecisao.DoItemDoEdital(preliminar.ItemDoEdital);
        MotivoDeDecisaoDoProcesso[] doItem = [.. publicados.Where(motivo => motivo.Tipo == TipoMotivoDeDecisao.Classificacao && motivo.Lugar == lugar)];
        return Result<MotivosRepetidos>.Success(new(iguais.ToDictionary(static parecer => parecer.InscricaoId,
            parecer => new MotivoRepetido(parecer.Id, TextoDoMotivo.De(parecer, doItem))), versao.VersaoConfiguracaoId));
    }

    private static bool Iguais(Guid inscricaoId, CalculoDaClassificacao anterior, ConfiguracaoVigente versaoAnterior,
        CalculoDaClassificacao atual, ConfiguracaoVigente versaoAtual)
    {
        CausasDaInscricaoNoCalculo? causas = Causas(anterior, inscricaoId, versaoAnterior);
        return causas is not null && causas == Causas(atual, inscricaoId, versaoAtual);
    }

    private static CausasDaInscricaoNoCalculo? Causas(CalculoDaClassificacao calculo, Guid inscricaoId, ConfiguracaoVigente versao) =>
        CausasDaInscricaoNoCalculo.De(calculo.Ofertas.SelectMany(oferta => oferta.Participacoes
            .Where(participacao => participacao.InscricaoId == inscricaoId)
            .Select(participacao => (oferta.OfertaCursoOrigemId, participacao))), versao.Configuracao.Avaliacao);

    private static Result<MotivosRepetidos> Vazio() => Result<MotivosRepetidos>.Success(new([], null));
}

internal static class TextoDoMotivo
{
    internal static EliminacaoPorParecer De(ParecerDaClassificacao parecer, MotivoDeDecisaoDoProcesso[] doItem) => new(
        doItem.FirstOrDefault(motivo => motivo.MotivoDeDecisaoOrigemId == parecer.MotivoId)?.Descricao
            ?? throw new InvalidOperationException("O motivo de um parecer não está na versão publicada que o cálculo usou."),
        [.. parecer.ItensDescumpridos.OrderBy(static descumprido => descumprido.Ordem).Select(static descumprido => descumprido.Item)]);
}
