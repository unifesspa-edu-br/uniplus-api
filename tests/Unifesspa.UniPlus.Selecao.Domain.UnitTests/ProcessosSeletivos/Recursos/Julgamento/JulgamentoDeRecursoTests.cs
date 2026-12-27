namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Recursos.Julgamento;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos.Julgamento;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static Unifesspa.UniPlus.Selecao.Domain.Enums.SentidoDoMotivo;

/// <summary>Abertura, encaminhamento e proposta.</summary>
public sealed class JulgamentoDeRecursoTests
{
    private static readonly Guid Banca = Guid.CreateVersion7();
    private static readonly Guid Versao = Guid.CreateVersion7();

    [Fact]
    public void Encaminhar_ComIndicacao_GuardaEmissorEConta()
    {
        JulgamentoDeRecurso julgamento = JulgamentoDeTeste.Aberto();
        PessoaDaBanca pessoa = new("emissor", "conta");

        EncaminhamentoDoRecurso encaminhamento = julgamento.Encaminhar(Banca, Versao, BancaDeTeste.Dia(1), pessoa).Value!;

        (encaminhamento.IndicadoPorEmissor, encaminhamento.IndicadoPorContaId).Should().Be((pessoa.Emissor, pessoa.ContaId));
    }

    [Fact]
    public void Encaminhar_SemIndicacao_NaoGuardaAutoria()
    {
        JulgamentoDeRecurso julgamento = JulgamentoDeTeste.Aberto();

        EncaminhamentoDoRecurso encaminhamento = julgamento.Encaminhar(Banca, Versao, BancaDeTeste.Dia(1)).Value!;

        encaminhamento.IndicadoPorEmissor.Should().BeNull();
        encaminhamento.IndicadoPorContaId.Should().BeNull();
    }

    [Fact]
    public void Encaminhar_MesmaBancaEVersaoComOutraPessoa_PreservaAutoriaOriginal()
    {
        JulgamentoDeRecurso julgamento = JulgamentoDeTeste.Aberto();
        PessoaDaBanca primeira = new("emissor", "conta");
        PessoaDaBanca outra = new("outro-emissor", "outra-conta");
        EncaminhamentoDoRecurso original = julgamento.Encaminhar(Banca, Versao, BancaDeTeste.Dia(1), primeira).Value!;

        EncaminhamentoDoRecurso repetido = julgamento.Encaminhar(Banca, Versao, BancaDeTeste.Dia(2), outra).Value!;

        repetido.Should().BeSameAs(original);
        (repetido.IndicadoPorEmissor, repetido.IndicadoPorContaId).Should().Be((primeira.Emissor, primeira.ContaId));
    }

    [Fact]
    public void Abrir_NasceSemRecursoEncaminhamentoNemProposta()
    {
        JulgamentoDeRecurso julgamento = JulgamentoDeTeste.Aberto();

        julgamento.AbertoEm.Should().Be(BancaDeTeste.Dia(0));
        julgamento.Recursos.Should().BeEmpty();
        julgamento.EncaminhamentoAtual.Should().BeNull();
        julgamento.PropostaAtual.Should().BeNull();
    }

    [Fact]
    public void Encaminhar_MesmaBancaEVersao_DevolveOEncaminhamentoAtual()
    {
        JulgamentoDeRecurso julgamento = JulgamentoDeTeste.Aberto();

        EncaminhamentoDoRecurso primeiro = julgamento.Encaminhar(Banca, Versao, BancaDeTeste.Dia(1)).Value!;
        EncaminhamentoDoRecurso repetido = julgamento.Encaminhar(Banca, Versao, BancaDeTeste.Dia(2)).Value!;

        repetido.Should().BeSameAs(primeiro);
        (primeiro.JulgamentoId, primeiro.ProcessoSeletivoId).Should().Be((julgamento.Id, julgamento.ProcessoSeletivoId));
        julgamento.Encaminhamentos.Should().ContainSingle();
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void Encaminhar_OutraBancaOuOutraVersao_NumeraOSeguinte(bool outraBanca, bool outraVersao)
    {
        JulgamentoDeRecurso julgamento = JulgamentoDeTeste.Aberto();
        julgamento.Encaminhar(Banca, Versao, BancaDeTeste.Dia(1));

        EncaminhamentoDoRecurso novo = julgamento.Encaminhar(outraBanca ? Guid.CreateVersion7() : Banca,
            outraVersao ? Guid.CreateVersion7() : Versao, BancaDeTeste.Dia(2)).Value!;

        julgamento.EncaminhamentoAtual.Should().BeSameAs(novo);
        novo.Numero.Should().Be(2);
    }

    [Fact(DisplayName = "Antes do encaminhamento o julgamento não é de banca alguma, e essa recusa vem sozinha, mesmo com o prazo em curso")]
    public void Propor_SemEncaminhamento_NaoEncontraOJulgamento()
    {
        JulgamentoDeTeste teste = new();

        JulgamentoDeTeste.Aberto().Propor(teste.Atuacao(teste.Presidencia, dia: 0)).Errors.Select(erro => erro.Error.Code)
            .Should().Equal(JulgamentoDeRecursoErrorCodes.JulgamentoNaoEncontrado);
    }

    [Fact]
    public void Propor_VotacaoEncerrada_Recusa()
    {
        JulgamentoDeTeste teste = new();
        teste.Propor();
        teste.Votar(teste.Presidencia, Favoravel);
        teste.Votar(teste.Integrante, Favoravel);
        teste.Encerrar(teste.Presidencia).IsSuccess.Should().BeTrue();

        teste.RegistrarProposta().Errors.Select(erro => erro.Error.Code)
            .Should().Equal(JulgamentoDeRecursoErrorCodes.VotacaoEncerrada);
    }

    [Fact]
    public void Propor_ComVotacaoEmCurso_AbreVotacaoNovaSemOsVotosAntigos()
    {
        JulgamentoDeTeste teste = new();
        PropostaDoJulgamento primeira = teste.Propor();
        teste.Votar(teste.Presidencia, Favoravel);
        teste.Votar(teste.Integrante, Favoravel);

        PropostaDoJulgamento segunda = teste.Propor();

        segunda.Numero.Should().Be(2);
        teste.Julgamento.PropostaAtual.Should().BeSameAs(segunda);
        primeira.Votos.Should().HaveCount(2);
        teste.VotosQueContam.Should().BeEmpty();
        teste.Encerrar(teste.Presidencia).Error!.Message.Should().Be("Faltam 2 votos para encerrar a votação.");
        teste.Votar(teste.Presidencia, Favoravel).Value!.NumeroNoLugar.Should().Be(1);
    }

    [Fact(DisplayName = "Encaminhar à mesma banca e versão depois da proposta cria outro encaminhamento, e os votos antigos não decidem")]
    public void Encaminhar_MesmaBancaEVersaoComProposta_DeixaAPropostaEOsVotosParaTras()
    {
        JulgamentoDeTeste teste = new();
        PropostaDoJulgamento antiga = teste.Propor();
        teste.EncerrarVotacao(Favoravel);

        EncaminharDeNovo(teste.Julgamento).Numero.Should().Be(2);

        teste.Julgamento.PropostaAtual.Should().BeNull();
        MotivoDeDecisaoDoProcesso motivo = teste.Motivo(Favoravel);
        teste.Decidir(teste.Pedido(motivo) with { PropostaId = antiga.Id }, [motivo]).Errors.Select(erro => erro.Error.Code)
            .Should().Equal(JulgamentoDeRecursoErrorCodes.VotoSemProposta);
    }

    [Fact(DisplayName = "O encaminhamento feito depois da proposta se reaproveita até receber a própria proposta, que começa sem votos")]
    public void Encaminhar_DepoisDeDeixarAPropostaParaTras_ReaproveitaOEncaminhamentoSemProposta()
    {
        JulgamentoDeTeste teste = new();
        teste.Propor();
        teste.Votar(teste.Integrante, Favoravel);
        EncaminhamentoDoRecurso novo = EncaminharDeNovo(teste.Julgamento);

        EncaminharDeNovo(teste.Julgamento).Should().BeSameAs(novo);

        teste.Propor().EncaminhamentoId.Should().Be(novo.Id);
        teste.VotosQueContam.Should().BeEmpty();
    }

    /// <summary>Encaminha à mesma banca, pela mesma versão do encaminhamento atual.</summary>
    private static EncaminhamentoDoRecurso EncaminharDeNovo(JulgamentoDeRecurso julgamento) => julgamento.Encaminhar(
        julgamento.EncaminhamentoAtual!.BancaId, julgamento.EncaminhamentoAtual.VersaoRegenteId, BancaDeTeste.Dia(3)).Value!;

    [Fact]
    public void Encaminhar_DeNovo_APropostaAnteriorDeixaDeAceitarVotoEAceitaOutra()
    {
        JulgamentoDeTeste teste = new();
        PropostaDoJulgamento antiga = teste.Propor();
        teste.Julgamento.Encaminhar(teste.Banca.Id, Versao, BancaDeTeste.Dia(2));

        teste.Julgamento.PropostaAtual.Should().BeNull();
        teste.Votar(teste.Presidencia, Favoravel, propostaId: antiga.Id).Errors.Select(erro => erro.Error.Code)
            .Should().Equal(JulgamentoDeRecursoErrorCodes.VotoSemProposta);
        teste.Propor().EncaminhamentoId.Should().Be(teste.Julgamento.EncaminhamentoAtual!.Id);
    }
}
