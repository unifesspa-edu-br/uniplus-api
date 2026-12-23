namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Permissoes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Authorization.Catalogo;
using Unifesspa.UniPlus.Authorization.Decisao;
using Unifesspa.UniPlus.Authorization.Projecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;

public sealed class PermissoesDoParecerDaClassificacaoTests
{
    [Fact(DisplayName = "Emitir o parecer sobre a classificação exige a banca da fase, a designação a ela e protege como dado sensível")]
    public void Catalogo_EmitirParecerDeClassificacao_ExigeBancaDaFaseEDesignacao()
    {
        DefinicaoDePermissao definicao = CatalogoDePermissoes<PermissaoSelecao>.Obter(PermissaoSelecao.InscricoesEmitirParecerDeClassificacao);

        definicao.Codigo.Should().Be("selecao:inscricoes:emitir-parecer-de-classificacao");
        definicao.Requisito.Sensibilidade.Should().Be(ClassificacaoDeProtecao.Sensivel);
        definicao.Requisito.EscopoContextoObrigatorio.Should().Equal(
            CamposDeContexto.UnidadeProprietariaId, "processoId", CamposDeContexto.FaseId, CamposDeContexto.BancaId);
        definicao.Requisito.VerificacoesDeContexto.Should().Equal(DesignacaoNaBancaCheck.NomeCanonico);
        definicao.Requisito.BaseLegalPadrao.Should().NotBeNullOrWhiteSpace();
        definicao.Natureza.Should().Be(NaturezaDoItem.Nenhuma);
        definicao.Descricao.Should().Contain("unidade responsável pela fase");
    }
}
