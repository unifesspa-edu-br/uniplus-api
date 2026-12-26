namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Permissoes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Authorization.Catalogo;
using Unifesspa.UniPlus.Authorization.Decisao;
using Unifesspa.UniPlus.Authorization.Projecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;

public sealed class PermissaoDeConsultarAvaliacoesTests
{
    [Fact(DisplayName = "Consultar a avaliação exige a banca da etapa, a inscrição e a designação, e protege como dado pessoal")]
    public void Catalogo_ConsultarAvaliacao_ExigeBancaDaEtapaInscricaoEDesignacao()
    {
        DefinicaoDePermissao definicao = CatalogoDePermissoes<PermissaoSelecao>.Obter(PermissaoSelecao.AvaliacoesConsultar);

        definicao.Codigo.Should().Be("selecao:avaliacoes:consultar");
        definicao.Requisito.Sensibilidade.Should().Be(ClassificacaoDeProtecao.Pessoal);
        definicao.Requisito.EscopoContextoObrigatorio.Should().Equal(CamposDeContexto.UnidadeProprietariaId, "processoId",
            CamposDeContexto.FaseId, CamposDeContexto.EtapaId, CamposDeContexto.BancaId, CamposDeContexto.InscricaoId);
        definicao.Requisito.VerificacoesDeContexto.Should().Equal(DesignacaoNaBancaCheck.NomeCanonico);
        definicao.Requisito.BaseLegalPadrao.Should().NotBeNullOrWhiteSpace();
        definicao.Natureza.Should().Be(NaturezaDoItem.Nenhuma);
    }
}
