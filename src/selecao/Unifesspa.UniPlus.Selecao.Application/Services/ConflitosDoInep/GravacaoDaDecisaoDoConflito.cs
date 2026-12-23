namespace Unifesspa.UniPlus.Selecao.Application.Services.ConflitosDoInep;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Selecao.Application.Services.DecisaoDaHomologacao;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class GravacaoDaDecisaoDoConflito(ICifradorDeTextoSensivel cifrador, ComparacaoDoParecer comparacao,
    IDecisoesDoConflitoDoInepRepository decisoes, IUserContext usuario)
{
    internal async Task<DecisaoDoConflitoDoInep> GravarAsync((AvaliacaoDoConflito Avaliacao, bool Completada) dados, Guid versaoConfiguracaoId, Guid bancaId,
        TextoSensivel justificativa, DateTimeOffset instante, Guid? vigenteId, CancellationToken cancellationToken)
    {
        AvaliacaoDoConflito avaliacao = dados.Avaliacao;
        TextoSensivelCifrado cifrada = await cifrador.CifrarAsync(justificativa, cancellationToken).ConfigureAwait(false);
        AutoriaDoRegistro autoria = new(usuario.UserId!, usuario.NomeCompleto, instante);
        DecisaoDoConflitoDoInep decisao = DecisaoDoConflitoDoInep.Criar(avaliacao, versaoConfiguracaoId,
            bancaId, cifrada, autoria, vigenteId);
        if (dados.Completada) decisoes.AdicionarAvaliacao(avaliacao);
        decisoes.Adicionar(decisao);
        return decisao;
    }

    internal async Task<(DecisaoDoConflitoDoInep? Vigente, bool Repetida)> ConferirVigenteAsync(
        Guid ocorrenciaId, Guid ofertaCursoId, bool cursoAtual, LinhaDoConflito? linha,
        TextoSensivel? textoParaComparacao, CancellationToken cancellationToken)
    {
        if (!cursoAtual || linha is null) return (null, false);
        DecisaoDoConflitoDoInep? vigente = await decisoes.ObterVigenteAsync(ocorrenciaId, ofertaCursoId, cancellationToken).ConfigureAwait(false);
        if (vigente is null) return (null, false);
        bool repetida = textoParaComparacao is not null && vigente.LinhaDoConflitoId == linha.Id &&
            await comparacao.MesmoTextoAsync(textoParaComparacao, vigente.Justificativa, cancellationToken).ConfigureAwait(false);
        return (vigente, repetida);
    }
}
