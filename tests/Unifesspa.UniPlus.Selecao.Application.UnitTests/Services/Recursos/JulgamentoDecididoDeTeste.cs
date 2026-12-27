namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.Recursos;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos.Julgamento;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>Um julgamento já indeferido por uma banca de três integrantes, com o voto de dois deles.</summary>
internal static class JulgamentoDecididoDeTeste
{
    private const string Justificativa = "Justificativa de teste.";
    private static readonly DateTimeOffset FimDoPrazo = BancaDeTeste.Dia(1);

    internal static JulgamentoDeRecurso Da(DecisaoContestada contestada) =>
        Decidir(JulgamentoDeRecurso.Abrir(Guid.CreateVersion7(), Guid.CreateVersion7(), contestada, BancaDeTeste.Dia(0)));

    /// <summary>Encaminha o julgamento aberto e o decide, com os recursos que ele já reúne.</summary>
    internal static JulgamentoDeRecurso Decidir(JulgamentoDeRecurso julgamento)
    {
        julgamento.Encaminhar(Guid.CreateVersion7(), Guid.CreateVersion7(), FimDoPrazo);
        DecisaoContestada contestada = julgamento.Contestada;
        (AtuacaoNoJulgamento presidencia, Guid proposta) = VotarEEncerrar(julgamento);
        MotivoDeDecisao motivo = MotivoDeDecisao.Criar(new CamposDoMotivo(
            contestada.TipoDeDecisao.Codigo(), "MOTIVO_DE_TESTE", "Motivo fictício", null, SentidoDoMotivo.Desfavoravel)).ValorEsperado();
        MotivoDeDecisaoDoProcesso escolhido = MotivoDeDecisaoDoProcesso.Copiar(
            julgamento.ProcessoSeletivoId, contestada.Lugar, motivo, versaoDeEntrada: 1, justificativa: null);
        julgamento.Decidir(presidencia, new(proposta, motivo.Id, Justificativa), new([escolhido], false), TextoSensivelCifrado.Reidratar([1]))
            .IsSuccess.Should().BeTrue();
        return julgamento;
    }

    /// <summary>A presidência de uma banca de teste registra uma proposta.</summary>
    internal static void Propor(JulgamentoDeRecurso julgamento)
    {
        BancaDeTeste banca = new(julgamento.EncaminhamentoAtual!.BancaId);
        julgamento.Propor(Atuacao(banca, banca.Titular("presidencia", FuncaoNaBanca.Presidencia))).ValorEsperado();
    }

    private static (AtuacaoNoJulgamento Presidencia, Guid Proposta) VotarEEncerrar(JulgamentoDeRecurso julgamento)
    {
        BancaDeTeste banca = new(julgamento.EncaminhamentoAtual!.BancaId);
        DesignacaoNaBanca presidente = banca.Titular("presidencia", FuncaoNaBanca.Presidencia);
        banca.Titular("vice", FuncaoNaBanca.VicePresidencia);
        DesignacaoNaBanca integrante = banca.Titular("integrante");
        AtuacaoNoJulgamento presidencia = Atuacao(banca, presidente);
        Guid proposta = julgamento.Propor(presidencia).ValorEsperado().Id;
        julgamento.Votar(presidencia, proposta, SentidoDoMotivo.Desfavoravel).IsSuccess.Should().BeTrue();
        julgamento.Votar(Atuacao(banca, integrante), proposta, SentidoDoMotivo.Desfavoravel).IsSuccess.Should().BeTrue();
        julgamento.Encerrar(presidencia, proposta).IsSuccess.Should().BeTrue();
        return (presidencia, proposta);
    }

    private static AtuacaoNoJulgamento Atuacao(BancaDeTeste banca, DesignacaoNaBanca quem) =>
        new(new(quem.Pessoa, banca.LugaresNoDia(2), Regra(), BancaDeTeste.Dia(2)), new(FimDoPrazo, DocumentosPorConcluir: 0));

    internal static RegraDeDeliberacao Regra() => RegraDeDeliberacao.Criar(new(
        ModoDeDeliberacao.ColegiadaComVotacao.Codigo(), Integrantes: 3, Suplentes: 0,
        new(2, CriterioDeVotacao.MaioriaSimples.Codigo(), DesempateDaVotacao.VotoDaPresidencia.Codigo(), EncerramentoDaVotacao.PresidenciaNoQuorum.Codigo(), null),
        TemVicePresidente: true)).ValorEsperado();
}
