namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Recursos.Julgamento;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos.Julgamento;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ComposicaoDasBancas;

using static Unifesspa.UniPlus.Selecao.Domain.Enums.SentidoDoMotivo;

/// <summary>Abertura, recebimento, encaminhamento e proposta.</summary>
public sealed class JulgamentoDeRecursoTests
{
    private static readonly Guid Banca = Guid.CreateVersion7();
    private static readonly Guid Versao = Guid.CreateVersion7();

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
    public void Receber_DecisaoRepetida_NaoDuplica()
    {
        JulgamentoDeRecurso julgamento = JulgamentoDeTeste.Aberto();
        Guid primeira = Guid.CreateVersion7();
        Guid segunda = Guid.CreateVersion7();

        julgamento.Receber(primeira);
        julgamento.Receber(segunda);
        julgamento.Receber(primeira);

        julgamento.Recursos.Select(recurso => recurso.DecisaoRecorridaId).Should().Equal(primeira, segunda);
    }

    [Fact]
    public void Encaminhar_MesmaBancaEVersao_DevolveOEncaminhamentoAtual()
    {
        JulgamentoDeRecurso julgamento = JulgamentoDeTeste.Aberto();

        EncaminhamentoDoRecurso primeiro = julgamento.Encaminhar(Banca, Versao, null, BancaDeTeste.Dia(1)).Value!;
        EncaminhamentoDoRecurso repetido = julgamento.Encaminhar(Banca, Versao, JulgamentoDeTeste.Autoria, BancaDeTeste.Dia(2)).Value!;

        repetido.Should().BeSameAs(primeiro);
        primeiro.EncaminhadoPor.Should().BeNull();
        julgamento.Encaminhamentos.Should().ContainSingle();
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void Encaminhar_OutraBancaOuOutraVersao_NumeraOSeguinte(bool outraBanca, bool outraVersao)
    {
        JulgamentoDeRecurso julgamento = JulgamentoDeTeste.Aberto();
        julgamento.Encaminhar(Banca, Versao, null, BancaDeTeste.Dia(1));

        EncaminhamentoDoRecurso novo = julgamento.Encaminhar(outraBanca ? Guid.CreateVersion7() : Banca,
            outraVersao ? Guid.CreateVersion7() : Versao, JulgamentoDeTeste.Autoria, BancaDeTeste.Dia(2)).Value!;

        julgamento.EncaminhamentoAtual.Should().BeSameAs(novo);
        novo.Numero.Should().Be(2);
        novo.EncaminhadoPor.Should().Be("conta-de-teste");
    }

    [Fact]
    public void Propor_SemEncaminhamento_Recusa() =>
        JulgamentoDeTeste.Aberto().Propor(true, JulgamentoDeTeste.Autoria).Errors.Select(erro => erro.Error.Code)
            .Should().Equal(JulgamentoDeRecursoErrorCodes.SemEncaminhamento);

    [Fact]
    public void Propor_VotacaoEncerrada_Recusa()
    {
        JulgamentoDeTeste teste = new();
        teste.Propor();
        teste.Votar(teste.Presidencia, Favoravel);
        teste.Votar(teste.Integrante, Favoravel);
        teste.Encerrar(teste.Presidencia).IsSuccess.Should().BeTrue();

        teste.Julgamento.Propor(true, JulgamentoDeTeste.Autoria).Errors.Select(erro => erro.Error.Code)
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
        teste.Encerrar(teste.Presidencia).Error!.Message.Should().Be("Faltam 2 votos para atingir o quórum.");
        teste.Votar(teste.Presidencia, Favoravel).Value!.NumeroNoLugar.Should().Be(1);
    }

    [Fact]
    public void Encaminhar_DeNovo_APropostaAnteriorDeixaDeAceitarVotoEAceitaOutra()
    {
        JulgamentoDeTeste teste = new();
        PropostaDoJulgamento antiga = teste.Propor();
        teste.Julgamento.Encaminhar(Banca, Versao, null, BancaDeTeste.Dia(2));

        teste.Julgamento.PropostaAtual.Should().BeNull();
        teste.Votar(teste.Presidencia, Favoravel, propostaId: antiga.Id).Errors.Select(erro => erro.Error.Code)
            .Should().Equal(JulgamentoDeRecursoErrorCodes.VotoSemProposta);
        teste.Propor().EncaminhamentoId.Should().Be(teste.Julgamento.EncaminhamentoAtual!.Id);
    }
}
