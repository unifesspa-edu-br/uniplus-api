namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.AcessoPelaBanca;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries.AgendaDasBancas;

public sealed class QuemLeQuemEstaNaBancaTests
{
    [Fact(DisplayName = "Quem entrou só para marcar precisa estar designado à banca ou indicar a banca, nesta ordem")]
    public void ParaLerQuemEstaNaBanca_SoParaMarcar_PedeADesignacaoOuAIndicacao()
    {
        CenarioDasConsultasDaAgenda cenario = new(PermissaoSelecao.SessoesDaBancaAgendar);

        cenario.Acesso.ParaLerQuemEstaNaBanca(cenario.Agenda.Banca.ProcessoSeletivoId).Select(static pedida => pedida.Permissao.Permissao)
            .Should().Equal(PermissaoSelecao.SessoesDaBancaConsultar.Codigo, PermissaoSelecao.BancasIndicar.Codigo);
    }

    [Theory]
    [MemberData(nameof(PermissoesDaBanca))]
    public void ParaLerQuemEstaNaBanca_ComoBanca_NaoPedeNada(PermissaoSelecao permissao)
    {
        CenarioDasConsultasDaAgenda cenario = new(permissao);

        cenario.Acesso.ParaLerQuemEstaNaBanca(cenario.Agenda.Banca.ProcessoSeletivoId).Should().BeEmpty();
    }

    public static TheoryData<PermissaoSelecao> PermissoesDaBanca => [PermissaoSelecao.SessoesDaBancaConduzir, PermissaoSelecao.SessoesDaBancaConsultar];
}
