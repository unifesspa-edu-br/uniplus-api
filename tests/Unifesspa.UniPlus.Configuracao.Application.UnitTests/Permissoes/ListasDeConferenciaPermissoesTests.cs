namespace Unifesspa.UniPlus.Configuracao.Application.UnitTests.Permissoes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Authorization.Decisao;
using Unifesspa.UniPlus.Configuracao.Application.Permissoes;
using Unifesspa.UniPlus.Kernel.Domain.Enums;

public sealed class ListasDeConferenciaPermissoesTests
{
    [Theory]
    [InlineData(PermissaoConfiguracao.ListasDeConferenciaManter, "configuracao:listas-de-conferencia:manter", false)]
    [InlineData(PermissaoConfiguracao.ListasDeConferenciaConsultar, "configuracao:listas-de-conferencia:consultar", false)]
    [InlineData(PermissaoConfiguracao.ListasDeConferenciaConsultarNaUnidade, "configuracao:listas-de-conferencia:consultar-na-unidade", true)]
    public void Permissao_Catalogada_TemCodigoEAlcance(PermissaoConfiguracao permissao, string codigo, bool unidade)
    {
        permissao.Codigo.Should().Be(codigo);
        permissao.Requisito.Sensibilidade.Should().Be(ClassificacaoDeProtecao.Interno);
        if (unidade) permissao.Requisito.EscopoContextoObrigatorio.Should().Equal(CamposDeContexto.UnidadeProprietariaId);
        else permissao.Requisito.EscopoContextoObrigatorio.Should().BeEmpty();
    }
}
