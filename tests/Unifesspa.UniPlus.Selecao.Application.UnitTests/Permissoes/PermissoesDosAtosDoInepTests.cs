namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Permissoes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Authorization.Catalogo;
using Unifesspa.UniPlus.Authorization.Decisao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;

/// <summary>
/// Gerar o envio ao INEP e importar o retorno são da presidência da banca que consulta o INEP; consultar o que foi gerado e
/// importado basta estar designado a ela. Todas valem na unidade da fase e situam a banca.
/// </summary>
public sealed class PermissoesDosAtosDoInepTests
{
    private static readonly string[] ContextoDaBancaDaFase =
        [CamposDeContexto.UnidadeProprietariaId, "processoId", CamposDeContexto.FaseId, CamposDeContexto.BancaId];

    [Theory]
    [InlineData(PermissaoSelecao.EnviosInepGerar, "selecao:envios-inep:gerar", ClassificacaoDeProtecao.Identificador, ExercicioDaPresidenciaDaBancaCheck.NomeDaVerificacao)]
    [InlineData(PermissaoSelecao.NotasEnemImportar, "selecao:notas-enem:importar", ClassificacaoDeProtecao.Pessoal, ExercicioDaPresidenciaDaBancaCheck.NomeDaVerificacao)]
    [InlineData(PermissaoSelecao.LotesDoRetornoDoInepConsultar, "selecao:lotes-notas-enem:consultar", ClassificacaoDeProtecao.Pessoal, DesignacaoNaBancaCheck.NomeCanonico)]
    [InlineData(PermissaoSelecao.EnviosDoInepConsultar, "selecao:envios-inep:consultar", ClassificacaoDeProtecao.Pessoal, DesignacaoNaBancaCheck.NomeCanonico)]
    [InlineData(PermissaoSelecao.NotasEnemResolverConflito, "selecao:notas-enem:resolver-conflito", ClassificacaoDeProtecao.Pessoal, DesignacaoNaBancaCheck.NomeCanonico)]
    public void Catalogo_AtoDoInep_ExigeBancaDaFaseEAVerificacaoDaFuncao(
        PermissaoSelecao permissao, string codigo, ClassificacaoDeProtecao classificacao, string verificacao)
    {
        DefinicaoDePermissao definicao = CatalogoDePermissoes<PermissaoSelecao>.Obter(permissao);

        definicao.Codigo.Should().Be(codigo);
        definicao.Requisito.Sensibilidade.Should().Be(classificacao);
        definicao.Requisito.EscopoContextoObrigatorio.Should().Equal(ContextoDaBancaDaFase);
        definicao.Requisito.EscopoContextoObrigatorio.Should().NotContain(CamposDeContexto.EtapaId, "só a banca de etapa leva a etapa");
        definicao.Requisito.VerificacoesDeContexto.Should().Equal(verificacao);
        definicao.Requisito.BaseLegalPadrao.Should().NotBeNullOrWhiteSpace();
        definicao.Nome.Should().NotBeNullOrWhiteSpace();
        if (permissao == PermissaoSelecao.NotasEnemResolverConflito)
            definicao.Descricao.Should().Be("Escolher a linha do retorno do INEP de cada curso quando a mesma pessoa tem duas linhas");
        else
            definicao.Descricao.Should().Contain("unidade responsável pela fase");
    }

    [Fact(DisplayName = "importar só importa: a consulta dos lotes e dos envios saiu para permissões próprias")]
    public void Importar_NaoConsultaMais()
    {
        CatalogoDePermissoes<PermissaoSelecao>.Obter(PermissaoSelecao.NotasEnemImportar).Descricao
            .Should().NotContain("consulta os lotes").And.NotContain("nos processos da unidade proprietária");
        CatalogoDePermissoes<PermissaoSelecao>.Obter(PermissaoSelecao.EnviosInepGerar).Descricao
            .Should().NotContain("consulta os envios").And.NotContain("nos processos da unidade proprietária");
    }
}
