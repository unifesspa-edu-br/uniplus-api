namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Recursos.Julgamento;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos.Julgamento;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ComposicaoDasBancas;

using static Unifesspa.UniPlus.Selecao.Domain.Enums.SentidoDoMotivo;

/// <summary>Abertura, encaminhamento e proposta.</summary>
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
    public void Encaminhar_MesmaBancaEVersao_DevolveOEncaminhamentoAtual()
    {
        JulgamentoDeRecurso julgamento = JulgamentoDeTeste.Aberto();

        EncaminhamentoDoRecurso primeiro = julgamento.Encaminhar(Banca, Versao, null, BancaDeTeste.Dia(1)).Value!;
        EncaminhamentoDoRecurso repetido = julgamento.Encaminhar(Banca, Versao, JulgamentoDeTeste.Autoria, BancaDeTeste.Dia(2)).Value!;

        repetido.Should().BeSameAs(primeiro);
        primeiro.EncaminhadoPor.Should().BeNull();
        (primeiro.JulgamentoId, primeiro.ProcessoSeletivoId).Should().Be((julgamento.Id, julgamento.ProcessoSeletivoId));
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
    public void Propor_SemEncaminhamento_Recusa()
    {
        JulgamentoDeTeste teste = new();

        JulgamentoDeTeste.Aberto().Propor(teste.Atuacao(teste.Presidencia), new(ItemMelhora: true, []), []).Errors.Select(erro => erro.Error.Code)
            .Should().Equal(JulgamentoDeRecursoErrorCodes.SemEncaminhamento);
    }

    [Fact]
    public void Propor_VotacaoEncerrada_Recusa()
    {
        JulgamentoDeTeste teste = new();
        teste.Propor();
        teste.Votar(teste.Presidencia, Favoravel);
        teste.Votar(teste.Integrante, Favoravel);
        teste.Encerrar(teste.Presidencia).IsSuccess.Should().BeTrue();

        teste.ProporNoDia().Errors.Select(erro => erro.Error.Code)
            .Should().Equal(JulgamentoDeRecursoErrorCodes.VotacaoEncerrada);
    }

    [Fact]
    public void Propor_DentroDoPrazoDeRecurso_RecusaENaoRegistra()
    {
        JulgamentoDeTeste teste = new();

        teste.ProporNoDia(dia: 0).Errors.Select(erro => erro.Error.Code).Should().Equal(JulgamentoDeRecursoErrorCodes.PrazoEmCurso);
        teste.Julgamento.Propostas.Should().BeEmpty();
    }

    [Fact]
    public void Propor_NoUltimoInstanteDoPrazo_Recusa()
    {
        JulgamentoDeTeste teste = new();
        AtuacaoNoJulgamento atuacao = teste.Atuacao(teste.Presidencia) with
        {
            Instante = BancaDeTeste.Dia(JulgamentoDeTeste.FimDoPrazo).AddTicks(-1),
        };

        teste.Julgamento.Propor(atuacao, new(ItemMelhora: true, []), []).Errors.Select(erro => erro.Error.Code)
            .Should().Equal(JulgamentoDeRecursoErrorCodes.PrazoEmCurso);
    }

    [Fact]
    public void Propor_NoInstanteDoFimDoPrazo_RegistraQuemPropoeEOInstante()
    {
        JulgamentoDeTeste teste = new();
        AtuacaoNoJulgamento atuacao = teste.Atuacao(teste.Presidencia, JulgamentoDeTeste.FimDoPrazo) with
        {
            Pessoa = new("emissor", "quem-propoe", "Pessoa de Teste"),
        };

        PropostaDoJulgamento proposta = teste.Julgamento.Propor(atuacao, new(ItemMelhora: false, []), []).Value!;

        (proposta.RegistradaPor, proposta.RegistradaPorNome, proposta.RegistradaEm, proposta.ItemMelhora)
            .Should().Be(("quem-propoe", "Pessoa de Teste", BancaDeTeste.Dia(JulgamentoDeTeste.FimDoPrazo), false));
    }

    [Fact]
    public void Propor_SemEncaminhamento_TodasAsRecusasSaemNaOrdem()
    {
        JulgamentoDeTeste teste = new();
        AtuacaoNoJulgamento atuacao = teste.Atuacao(teste.Presidencia, dia: 0, impedida: true);

        JulgamentoDeTeste.Aberto().Propor(atuacao, new(ItemMelhora: true, []), []).Errors.Select(erro => erro.Error.Code).Should().Equal(
            JulgamentoDeRecursoErrorCodes.ImpedidoDeJulgar, JulgamentoDeRecursoErrorCodes.PrazoEmCurso,
            JulgamentoDeRecursoErrorCodes.SemEncaminhamento);
    }

    [Fact]
    public void Propor_JulgamentoConcluido_TodasAsRecusasSaemNaOrdem()
    {
        JulgamentoDeTeste teste = new();
        teste.Concluir();

        teste.ProporNoDia(dia: 0, impedida: true).Errors.Select(erro => erro.Error.Code).Should().Equal(
            JulgamentoDeRecursoErrorCodes.ImpedidoDeJulgar, JulgamentoDeRecursoErrorCodes.PrazoEmCurso,
            JulgamentoDeRecursoErrorCodes.JulgamentoConcluido, JulgamentoDeRecursoErrorCodes.VotacaoEncerrada);
        teste.Julgamento.Propostas.Should().ContainSingle();
    }

    [Fact]
    public void Propor_DentroDoPrazoEConcluidoComNotaInvalida_TodasAsRecusasSaemNaOrdem()
    {
        JulgamentoDeTeste teste = new();
        teste.Concluir();
        NotaInformadaNaProposta nota = new("2025", "MATEMATICA", 1001, SituacaoDaProvaNoEnem.Presente);

        teste.Julgamento.Propor(teste.Atuacao(teste.Presidencia, dia: 0, impedida: true), new(ItemMelhora: true, [nota]),
            [EdicaoDoEnemDaNota.De("2025")]).Errors.Select(erro => erro.Error.Code).Should().Equal(
                JulgamentoDeRecursoErrorCodes.ImpedidoDeJulgar, JulgamentoDeRecursoErrorCodes.PrazoEmCurso,
                JulgamentoDeRecursoErrorCodes.JulgamentoConcluido, JulgamentoDeRecursoErrorCodes.VotacaoEncerrada,
                JulgamentoDeRecursoErrorCodes.NotaInvalida);
        teste.Julgamento.Propostas.Should().ContainSingle();
    }

    [Theory]
    [InlineData(1001, false)]
    [InlineData(1000, true)]
    public void Propor_ComNota_RegistraSomenteQuandoElaEValida(int valor, bool registra)
    {
        JulgamentoDeTeste teste = new();
        NotaInformadaNaProposta nota = new("2025", "MATEMATICA", valor, SituacaoDaProvaNoEnem.Presente);

        teste.Julgamento.Propor(teste.Atuacao(teste.Presidencia), new(ItemMelhora: true, [nota]), [EdicaoDoEnemDaNota.De("2025")])
            .IsSuccess.Should().Be(registra);
        teste.Julgamento.Propostas.Should().HaveCount(registra ? 1 : 0);
    }

    [Fact]
    public void Propor_ComNotas_GuardaCadaNotaNaProposta()
    {
        JulgamentoDeTeste teste = new();
        NotaInformadaNaProposta[] notas =
        [
            new("2025", "MATEMATICA", 731.5m, SituacaoDaProvaNoEnem.Presente),
            new("2025", "REDACAO", 0, SituacaoDaProvaNoEnem.Ausente),
        ];

        PropostaDoJulgamento proposta = teste.Julgamento
            .Propor(teste.Atuacao(teste.Presidencia), new(ItemMelhora: true, notas), [EdicaoDoEnemDaNota.De("2025")]).Value!;

        proposta.Notas.Should().OnlyContain(nota => nota.PropostaId == proposta.Id && nota.EdicaoCodigo == "2025");
        proposta.Notas.Select(nota => (nota.AreaCodigo, nota.Nota, nota.Situacao)).Should().Equal(
            ("MATEMATICA", 731.5m, SituacaoDaProvaNoEnem.Presente), ("REDACAO", 0m, SituacaoDaProvaNoEnem.Ausente));
    }

    [Fact]
    public void Propor_SemNotas_NaoGuardaNota() => new JulgamentoDeTeste().Propor().Notas.Should().BeEmpty();

    [Fact(DisplayName = "O texto do pedido de proposta mostra só a quantidade de notas, sem revelar resultado nem nota")]
    public void Pedido_EmTexto_MostraSoAQuantidadeDeNotas()
    {
        NotaInformadaNaProposta nota = new("2025", "MATEMATICA", 731.5m, SituacaoDaProvaNoEnem.Presente);

        new PedidoDeProposta(ItemMelhora: true, [nota]).ToString().Should()
            .Be(new PedidoDeProposta(ItemMelhora: false, [nota]).ToString()).And.Contain("Notas = 1").And.NotContain("731");
        nota.ToString().Should().Contain("2025").And.Contain("MATEMATICA").And.NotContain("731").And.NotContain("Presente");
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
