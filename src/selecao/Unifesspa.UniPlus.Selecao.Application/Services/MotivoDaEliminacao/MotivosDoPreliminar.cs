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

public sealed class MotivosDoPreliminar(
    PreliminarDeOrigem origem, IPublicacoesDoCalculoRepository publicacoes, ILeitorDoCalculoDasInscricoes calculos,
    ConfiguracaoVigenteDoProcesso configuracoes, IPareceresDaClassificacaoRepository pareceres, TextoDoMotivo motivos)
{
    internal async Task<Result<MotivosRepetidos>> LerAsync(
        OcorrenciaDoItemDoEdital item, CalculoDaClassificacao definitivo, ConfiguracaoVigente versao,
        IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken)
    {
        if (ids.Count == 0) { return Vazio(); }
        Result<AtoPreliminar> ato = await origem.LerAsync(item, versao, cancellationToken).ConfigureAwait(false);
        if (ato.IsFailure) { return Result<MotivosRepetidos>.Failure(ato.Error!); }
        if (ato.Value!.Id is not { } atoId) { return Vazio(); }
        PublicacaoDoCalculo? publicacao = await publicacoes.ObterDoAtoAsync(atoId, cancellationToken).ConfigureAwait(false);
        if (publicacao is null) { return Vazio(); }
        CalculoDaClassificacao? preliminar = await calculos.LerAsync(item.ProcessoSeletivoId, publicacao.CalculoId, ids, cancellationToken).ConfigureAwait(false);
        return preliminar is null ? Vazio() : await CompararAsync(definitivo, versao, preliminar, ids, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result<MotivosRepetidos>> CompararAsync(
        CalculoDaClassificacao definitivo, ConfiguracaoVigente versao, CalculoDaClassificacao preliminar, IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken)
    {
        Result<ConfiguracaoVigente> anterior = await configuracoes.LerDaVersaoAsync(
            preliminar.ProcessoSeletivoId, preliminar.VersaoConfiguracaoId, cancellationToken).ConfigureAwait(false);
        if (anterior.IsFailure) { return Result<MotivosRepetidos>.Failure(anterior.Error!); }
        IReadOnlyDictionary<Guid, ParecerVigenteDaClassificacao> vigentes = await pareceres
            .ObterVigentesAsync(preliminar.OcorrenciaDoItem(), ids, cancellationToken).ConfigureAwait(false);
        ILookup<Guid, (Guid Curso, ParticipacaoNoCalculo Participacao)> anteriores = Participacoes(preliminar);
        ILookup<Guid, (Guid Curso, ParticipacaoNoCalculo Participacao)> atuais = Participacoes(definitivo);
        ParecerDaClassificacao[] iguais = [.. PareceresQueValem.Para(preliminar, vigentes.Values).Values
            .Where(parecer => ids.Contains(parecer.InscricaoId) && parecer.Sentido == SentidoDoMotivo.Desfavoravel && Iguais(parecer.InscricaoId, anteriores, anterior.Value!, atuais, versao))];
        if (iguais.Length == 0) { return Vazio(); }
        return await MontarAsync(preliminar, anterior.Value!, iguais, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result<MotivosRepetidos>> MontarAsync(
        CalculoDaClassificacao preliminar, ConfiguracaoVigente versao, ParecerDaClassificacao[] iguais, CancellationToken cancellationToken)
    {
        IReadOnlyDictionary<Guid, EliminacaoPorParecer> textos = await motivos.LerAsync(
            preliminar.OcorrenciaDoItem(), versao.NumeroDaVersao, iguais, cancellationToken).ConfigureAwait(false);
        return Result<MotivosRepetidos>.Success(new(iguais.ToDictionary(static parecer => parecer.InscricaoId,
            parecer => new MotivoRepetido(parecer.Id, textos[parecer.InscricaoId])), versao.VersaoConfiguracaoId));
    }

    private static bool Iguais(Guid inscricaoId, ILookup<Guid, (Guid Curso, ParticipacaoNoCalculo Participacao)> anterior,
        ConfiguracaoVigente versaoAnterior, ILookup<Guid, (Guid Curso, ParticipacaoNoCalculo Participacao)> atual, ConfiguracaoVigente versaoAtual)
    {
        CausasDaInscricaoNoCalculo? causas = CausasDaInscricaoNoCalculo.De(anterior[inscricaoId], versaoAnterior.Configuracao.Avaliacao);
        return causas is not null && causas == CausasDaInscricaoNoCalculo.De(atual[inscricaoId], versaoAtual.Configuracao.Avaliacao);
    }

    private static ILookup<Guid, (Guid Curso, ParticipacaoNoCalculo Participacao)> Participacoes(CalculoDaClassificacao calculo) =>
        calculo.Ofertas.SelectMany(oferta => oferta.Participacoes.Select(participacao => (oferta.OfertaCursoOrigemId, participacao)))
            .ToLookup(static par => par.participacao.InscricaoId);

    private static Result<MotivosRepetidos> Vazio() => Result<MotivosRepetidos>.Success(new([], null));
}
