namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Persistence;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.Votacao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.CadastroDeReserva;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.VotacaoNasBancas;
using Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.TestSupport;

/// <summary>O vínculo do parecer vigente, com a avaliação sem designação, é aceito pelo rastreamento do EF.</summary>
public sealed class ParecerDaVotacaoNoRastreamentoTests
{
    private static readonly DateTimeOffset Instante = new(2027, 2, 2, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void ConcluirPelaVotacao_AvaliacaoRastreada_MudaSoOParecerVigente()
    {
        using UniPlusDbContext contexto = ModeloDaSelecao.ContextoSemBanco();
        AvaliacaoDaConvocacao avaliacao = Avaliacao();
        contexto.Attach(avaliacao);

        ParecerDaBanca parecer = Concluir(avaliacao);
        contexto.Add(parecer);
        contexto.ChangeTracker.DetectChanges();

        EntityEntry<AvaliacaoDaConvocacao> entrada = contexto.Entry(avaliacao);
        entrada.Properties.Where(static propriedade => propriedade.IsModified)
            .Select(static propriedade => propriedade.Metadata.Name).Should().Equal(nameof(AvaliacaoDaConvocacao.ParecerVigenteId));
        (avaliacao.ParecerVigenteId, avaliacao.DesignacaoId).Should().Be((parecer.Id, null));
        contexto.Entry(parecer).Property(registro => registro.AtribuicaoId).CurrentValue.Should().BeNull();
    }

    private static AvaliacaoDaConvocacao Avaliacao() => AvaliacaoDaConvocacao.Do(EncaminhamentoDaConvocacao.Criar(
        new(Guid.CreateVersion7(), NumeroDaChamada.Criar(1).Value!, Guid.CreateVersion7(), Guid.CreateVersion7()),
        new(Guid.CreateVersion7(), Guid.CreateVersion7(), "LB_Q"), Guid.CreateVersion7(), Guid.CreateVersion7(), Instante));

    private static ParecerDaBanca Concluir(AvaliacaoDaConvocacao avaliacao)
    {
        VotacaoDaAvaliacao votacao = VotacaoDaAvaliacao.Criar(avaliacao.Id, 1,
            new(new ApuracaoDaVotacao(SentidoDoMotivo.Favoravel, 3, 0), FormaDoResultado.Unanimidade), [], null, Instante);
        DesignacaoNaBanca presidencia = DesignacaoNaBanca.Criar(Guid.CreateVersion7(), new PessoaDaBanca("emissor", "presidencia"),
            TitularidadeNaBanca.Titular, FuncaoNaBanca.Presidencia, Instante);
        Guid parecerId = Guid.CreateVersion7();
        ParecerFinalPreparado preparado = new(
            new(new(parecerId, true, Guid.CreateVersion7(), "Texto."), [], new(parecerId, null, [])),
            new(parecerId, ConteudoCifradoDoParecer.Reidratar([1]), [], ConteudoCifradoDasMarcacoes.Reidratar([2])));
        return avaliacao.ConcluirPelaVotacao(votacao, presidencia, preparado, [Guid.CreateVersion7()], null, Instante);
    }
}
