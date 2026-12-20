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

    internal Task<bool> EhRepeticaoDaVigenteAsync(TextoSensivel justificativa,
        DecisaoDoConflitoDoInep? vigente, CancellationToken cancellationToken) =>
        vigente is null ? Task.FromResult(false) : comparacao.MesmoTextoAsync(justificativa, vigente.Justificativa, cancellationToken);
}
