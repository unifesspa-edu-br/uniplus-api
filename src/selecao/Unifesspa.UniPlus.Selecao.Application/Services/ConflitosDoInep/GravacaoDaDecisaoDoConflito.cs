namespace Unifesspa.UniPlus.Selecao.Application.Services.ConflitosDoInep;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Selecao.Application.Services.DecisaoDaHomologacao;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class GravacaoDaDecisaoDoConflito(ICifradorDeTextoSensivel cifrador, ComparacaoDoParecer comparacao,
    IDecisoesDoConflitoDoInepRepository decisoes, IUserContext usuario)
{
    internal async Task<DecisaoDoConflitoDoInep> GravarAsync(AvaliacaoDoConflito avaliacao, Guid versaoConfiguracaoId, Guid bancaId,
        TextoSensivel justificativa, DateTimeOffset instante, CancellationToken cancellationToken)
    {
        TextoSensivelCifrado cifrada = await cifrador.CifrarAsync(justificativa, cancellationToken).ConfigureAwait(false);
        AutoriaDoRegistro autoria = new(usuario.UserId!, usuario.NomeCompleto, instante);
        (DecisaoDoConflitoDoInep Decisao, AvaliacaoDoConflito Avaliacao)? vigente = await decisoes.ObterVigenteAsync(avaliacao.OcorrenciaId, avaliacao.OfertaCursoId, cancellationToken).ConfigureAwait(false);
        DecisaoDoConflitoDoInep decisao = DecisaoDoConflitoDoInep.Criar(avaliacao, versaoConfiguracaoId,
            bancaId, cifrada, autoria, vigente?.Decisao.Id);
        decisoes.Adicionar(decisao);
        return decisao;
    }

    internal async Task<bool> EhRepeticaoDaVigenteAsync(TextoSensivel justificativa, int numeroDaLinha,
        (DecisaoDoConflitoDoInep Decisao, int NumeroDaLinha)? vigente, CancellationToken cancellationToken)
    {
        if (vigente is null || numeroDaLinha != vigente.Value.NumeroDaLinha) return false;
        return await comparacao.MesmoTextoAsync(justificativa, vigente.Value.Decisao.Justificativa, cancellationToken).ConfigureAwait(false);
    }
}
