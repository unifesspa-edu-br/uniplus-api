namespace Unifesspa.UniPlus.Configuracao.IntegrationTests.Cursos;

using AwesomeAssertions;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Configuracao.Infrastructure.Persistence.Repositories.Ordenacao;

/// <summary>
/// Os campos que a API declara aceitar e os campos que a listagem sabe ordenar
/// são declarados em camadas diferentes — contrato de um lado, coluna do outro.
/// Estes testes são o que impede os dois de divergirem.
/// </summary>
/// <remarks>
/// Sem eles, declarar um campo sem mapear a coluna produziria um 500 na primeira
/// vez que alguém o pedisse, e mapear sem declarar deixaria um campo funcional
/// porém invisível na documentação e recusado pela validação. Nenhum dos dois
/// apareceria em teste de caminho feliz.
/// </remarks>
public sealed class CatalogoDeOrdenacaoTests
{
    [Fact(DisplayName = "Todo campo que a API de Cursos declara tem coluna mapeada, e vice-versa")]
    public void Cursos_ContratoEMapeamento_Coincidem()
    {
        OrdenacaoDeCursos.CamposDeCursoMapeados.Should().BeEquivalentTo(CamposOrdenacaoCurso.Todos);
    }

    [Fact(DisplayName = "Todo campo que a API de Ofertas declara tem coluna mapeada, e vice-versa")]
    public void Ofertas_ContratoEMapeamento_Coincidem()
    {
        OrdenacaoDeCursos.CamposDeOfertaMapeados.Should().BeEquivalentTo(CamposOrdenacaoOfertaCurso.Todos);
    }

    [Fact(DisplayName = "Os campos declarados não se repetem")]
    public void CamposDeclarados_NaoSeRepetem()
    {
        CamposOrdenacaoCurso.Todos.Should().OnlyHaveUniqueItems();
        CamposOrdenacaoOfertaCurso.Todos.Should().OnlyHaveUniqueItems();
    }
}
