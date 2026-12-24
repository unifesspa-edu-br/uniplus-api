namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Permissoes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Authorization.Catalogo;
using Unifesspa.UniPlus.Authorization.Decisao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;

public sealed class PermissoesDeRecursoTests
{
    [Theory(DisplayName = "Julgar e presidir o julgamento valem na banca da fase, cada um com a verificação da função; julgar alcança dado sensível")]
    [InlineData(PermissaoSelecao.RecursosJulgar, "selecao:recursos:julgar", DesignacaoNaBancaCheck.NomeCanonico, ClassificacaoDeProtecao.Sensivel)]
    [InlineData(PermissaoSelecao.RecursosPresidirJulgamento, "selecao:recursos:presidir-julgamento", ExercicioDaPresidenciaDaBancaCheck.NomeDaVerificacao, ClassificacaoDeProtecao.Pessoal)]
    public void Catalogo_Recurso_ExigeBancaDaFaseEAVerificacaoDaFuncao(
        PermissaoSelecao permissao, string codigo, string verificacao, ClassificacaoDeProtecao classe)
    {
        DefinicaoDePermissao definicao = CatalogoDePermissoes<PermissaoSelecao>.Obter(permissao);

        definicao.Codigo.Should().Be(codigo);
        definicao.Requisito.Sensibilidade.Should().Be(classe);
        definicao.Requisito.EscopoContextoObrigatorio.Should().Equal(
            CamposDeContexto.UnidadeProprietariaId, "processoId", CamposDeContexto.FaseId, CamposDeContexto.BancaId);
        definicao.Requisito.VerificacoesDeContexto.Should().Equal(verificacao);
        definicao.Requisito.BaseLegalPadrao.Should().NotBeNullOrWhiteSpace();
        definicao.Descricao.Should().Contain("unidade responsável pela fase");
    }
}
