namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

internal sealed class AvaliacoesDaConvocacaoRepository(UniPlusDbContext contexto, IOptions<TravaDoProcessoOptions> opcoes)
    : IAvaliacoesDaConvocacaoRepository
{
    private readonly BloqueioDeLinhaComEsperaLimitada _bloqueio = new(contexto, opcoes.Value);

    public Task TravarAsync(Guid avaliacaoId, Guid bancaId, CancellationToken cancellationToken) =>
        _bloqueio.AdquirirAsync(InstrucaoDeBloqueio.AvaliacaoDaBanca, avaliacaoId, bancaId, cancellationToken);

    public Task<CadastroNaBanca?> ObterNaBancaAsync(Guid avaliacaoId, Guid bancaId, CancellationToken cancellationToken) =>
        (from avaliacao in contexto.AvaliacoesDaConvocacao
         join encaminhamento in contexto.EncaminhamentosDaConvocacao on avaliacao.EncaminhamentoId equals encaminhamento.Id
         where avaliacao.Id == avaliacaoId && encaminhamento.BancaId == bancaId
         select new CadastroNaBanca(avaliacao, encaminhamento.VersaoConfiguracaoId)).SingleOrDefaultAsync(cancellationToken);

    public Task<int> ContarDaDesignacaoAsync(Guid designacaoId, CancellationToken cancellationToken) =>
        contexto.AvaliacoesDaConvocacao.CountAsync(avaliacao => avaliacao.DesignacaoId == designacaoId, cancellationToken);

    public void Adicionar(AtribuicaoDaAvaliacao atribuicao)
    {
        ArgumentNullException.ThrowIfNull(atribuicao);
        contexto.AtribuicoesDaAvaliacao.Add(atribuicao);
    }
}
