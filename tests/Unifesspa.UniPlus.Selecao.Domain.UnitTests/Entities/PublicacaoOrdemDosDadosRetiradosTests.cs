namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class PublicacaoOrdemDosDadosRetiradosTests
{
    [Fact]
    public void DadosRetirados_ItensEGrupo_DevolveItensAntesDoCodigoDoGrupo()
    {
        CenarioDeRetificacaoDeTeste.Cenario cenario = CenarioDeRetificacaoDeTeste.Publicado();
        cenario.Processo.DefinirItens([], grupos: []).IsSuccess.Should().BeTrue();

        PendenciasDosFormularios.PendenciasDeDadoJaColetadoRemovido(cenario.Processo.Declaracao(), HistoricoDasVersoesPublicadas.Lido(cenario.Publicadas))
            .Select(static erro => (erro.Code, erro.Message)).Should().Equal(
                Recusa("NOVO"), Recusa("TEM_RENDA"), Recusa("FAMILIA"));
    }

    [Fact]
    public void DadosRetirados_ItensECampoDoGrupo_DevolveItensAntesDoCampo()
    {
        CenarioDeRetificacaoDeTeste.Cenario cenario = CenarioDeRetificacaoDeTeste.Publicado();
        cenario.Processo.DefinirItens([], grupos: [CenarioDeRetificacaoDeTeste.Familia(2, "OUTRO")]).IsSuccess.Should().BeTrue();

        PendenciasDosFormularios.PendenciasDeDadoJaColetadoRemovido(cenario.Processo.Declaracao(), HistoricoDasVersoesPublicadas.Lido(cenario.Publicadas))
            .Select(static erro => (erro.Code, erro.Message)).Should().Equal(
                Recusa("NOVO"), Recusa("TEM_RENDA"), Recusa("MEMBRO_RENDA"));
    }

    [Fact]
    public void DadosRetirados_HistoricoIlegivel_DevolveSomenteFalha()
    {
        CenarioDeRetificacaoDeTeste.Cenario cenario = CenarioDeRetificacaoDeTeste.Publicado();
        cenario.Processo.DefinirItens([], grupos: []).IsSuccess.Should().BeTrue();
        DomainError falha = new("Historico.Ilegivel", "Histórico ilegível");

        PendenciasDosFormularios.PendenciasDeDadoJaColetadoRemovido(cenario.Processo.Declaracao(), HistoricoDasVersoesPublicadas.Ilegivel(falha))
            .Select(static erro => (erro.Code, erro.Message)).Should().Equal(("Historico.Ilegivel", "Histórico ilegível"));
    }

    private static (string, string) Recusa(string dado) =>
        ("Retificacao.DadoJaColetadoRemovido", $"O dado '{dado}' já é coletado pelos formulários da inscrição do edital publicado: a retificação não o retira deles nem o passa de item para campo de grupo, ou de um grupo para outro.");
}
