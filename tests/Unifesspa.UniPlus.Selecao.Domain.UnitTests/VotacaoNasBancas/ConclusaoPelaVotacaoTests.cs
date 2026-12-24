namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.VotacaoNasBancas;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.VotacaoNasBancas;

using static AvaliacaoEmVotacaoDeTeste;
using static ParecerFinalDeTeste;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities.CadastroConcluidoDeTeste;

public sealed class ConclusaoPelaVotacaoTests
{
    private readonly AvaliacaoDaConvocacao _avaliacao = AvaliacaoLivre();
    private readonly AvaliacaoEmVotacaoDeTeste _teste;
    private readonly VotacaoDaAvaliacao _votacao;

    public ConclusaoPelaVotacaoTests()
    {
        _teste = new(avaliacaoId: _avaliacao.Id);
        _votacao = _teste.Decidida().Votacoes.Encerradas.Single();
    }

    private static ParecerFinalPreparado Deferido(string texto = "Atende ao edital.") =>
        Preparado(Parecer(texto), SentidoDoMotivo.Favoravel);

    private ParecerDaBanca Concluir(ParecerFinalPreparado preparado, ParecerDaBanca? ultimo = null) =>
        _avaliacao.ConcluirPelaVotacao(_votacao, _teste.Presidencia, preparado, Comprovantes, ultimo, Instante);

    [Fact]
    public void ConcluirPelaVotacao_PrimeiroParecer_FicaVigenteLigadoAVotacaoSemAtribuicao()
    {
        ParecerFinalPreparado preparado = Deferido();

        ParecerDaBanca parecer = Concluir(preparado);

        parecer.Should().BeEquivalentTo(new { preparado.Cifrado.Id, AvaliacaoId = _avaliacao.Id, Numero = 1, RegistradoEm = Instante });
        (parecer.VotacaoId, parecer.AtribuicaoId, parecer.DesignacaoId)
            .Should().Be((_votacao.Id, null, _teste.Presidencia.Id));
        parecer.RegistradoPorContaId.Should().Be(_teste.Presidencia.Pessoa.ContaId);
        parecer.Itens.Should().BeEmpty();
        parecer.ComprovantesConferidos.Should().Equal(Comprovantes.Order());
        (_avaliacao.ParecerVigenteId, _avaliacao.DesignacaoId, _avaliacao.AtribuicaoVigenteId)
            .Should().Be((parecer.Id, null, null));
        (_avaliacao.SituacaoNaVotacao, _avaliacao.Situacao)
            .Should().Be((SituacaoDoCadastroNaBanca.Concluida, SituacaoDoCadastroNaBanca.Concluida));
    }

    [Fact]
    public void ConcluirPelaVotacao_CorrecaoDoTexto_SubstituiOParecerNaMesmaVotacao()
    {
        ParecerDaBanca primeiro = Concluir(Deferido());

        ParecerDaBanca segundo = Concluir(Deferido("Texto corrigido."), primeiro);

        segundo.Should().BeEquivalentTo(new { Numero = 2, ParecerSubstituidoId = primeiro.Id, VotacaoId = _votacao.Id });
        _avaliacao.ParecerVigenteId.Should().Be(segundo.Id);
    }

    [Fact]
    public void ConcluirPelaVotacao_SemInformarOParecerVigente_Falha()
    {
        Concluir(Deferido());

        FluentActions.Invoking(() => Concluir(Deferido("Outro."))).Should().Throw<ArgumentException>().WithParameterName("ultimoParecer");
    }

    [Fact]
    public void ConcluirPelaVotacao_VotacaoDeOutraAvaliacao_FalhaENaoAltera()
    {
        VotacaoDaAvaliacao alheia = new AvaliacaoEmVotacaoDeTeste().Decidida().Votacoes.Encerradas.Single();

        FluentActions.Invoking(() => _avaliacao.ConcluirPelaVotacao(
                alheia, _teste.Presidencia, Deferido(), Comprovantes, null, Instante))
            .Should().Throw<ArgumentException>().WithParameterName("votacao");
        _avaliacao.ParecerVigenteId.Should().BeNull();
    }

    [Fact]
    public void ConcluirPelaVotacao_VotacaoSemMaioria_Falha()
    {
        VotacaoDaAvaliacao semMaioria = VotacaoDaAvaliacao.Criar(_avaliacao.Id, 1, null, [], null, Instante);

        FluentActions.Invoking(() => _avaliacao.ConcluirPelaVotacao(
                semMaioria, _teste.Presidencia, Deferido(), Comprovantes, null, Instante))
            .Should().Throw<ArgumentException>().WithParameterName("votacao");
    }

    [Fact]
    public void ConcluirPelaVotacao_ConteudoComSentidoQueAVotacaoNaoApurou_Falha()
    {
        ParecerFinalPreparado indeferido = Preparado(Parecer(motivo: MotivoDesfavoravel), SentidoDoMotivo.Desfavoravel);

        FluentActions.Invoking(() => Concluir(indeferido)).Should().Throw<ArgumentException>().WithParameterName("preparado");
        _avaliacao.ParecerVigenteId.Should().BeNull();
    }

    [Fact]
    public void ConcluirPelaVotacao_ComDecisaoPorDocumento_Falha()
    {
        ParecerFinalPreparado deferido = Deferido();
        ItemCifradoDoParecer item = new(Guid.CreateVersion7(), Guid.CreateVersion7(), Comprovantes[0],
            ConteudoCifradoDoParecer.Reidratar([1]));
        ParecerFinalPreparado comItem = deferido with { Cifrado = deferido.Cifrado with { Itens = [item] } };

        FluentActions.Invoking(() => Concluir(comItem)).Should().Throw<ArgumentException>().WithParameterName("cifrado");
    }

    [Fact]
    public void ConcluirPelaVotacao_SemComprovanteLido_Falha() =>
        FluentActions.Invoking(() => _avaliacao.ConcluirPelaVotacao(_votacao, _teste.Presidencia, Deferido(), [], null, Instante))
            .Should().Throw<ArgumentException>().WithParameterName("comprovantes");
}
