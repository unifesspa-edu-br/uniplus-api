namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// A visão do catálogo vivo para as conferências das regras: a fase de cada dado, os declarados, os de integração e as
/// dependências dos derivados que o próprio catálogo registra.
/// </summary>
public sealed class CatalogoDosDadosCitadosDoVivoTests
{
    private static DadoCandidatoView Dado(string codigo, OrigemDado origem, string fase, string? binding = null) =>
        CatalogoDoConjuntoBasico.Dados[0] with
        {
            Codigo = codigo,
            Origem = CodigoComRotulo<OrigemDado>.De(origem),
            PontoResolucao = fase,
            Binding = binding ?? VinculoDeDado.De(MecanismoDoVinculo.CampoFormulario, codigo),
        };

    private static readonly DadoCandidatoView[] Vivo =
    [
        Dado("DATA_NASCIMENTO", OrigemDado.Declarado, "INSCRICAO"),
        Dado("FAIXA_ETARIA", OrigemDado.Calculado, "INSCRICAO", VinculoDeDado.De(MecanismoDoVinculo.AtributoCandidato, "FAIXA_ETARIA")),
        Dado("NOTA_EXTERNA", OrigemDado.Integracao, "HABILITACAO", VinculoDeDado.De(MecanismoDoVinculo.Integracao, "SIGAA")),
        Dado("RENDA_DE_MEMBRO", OrigemDado.Declarado, "INSCRICAO"),
        Dado("REGRA", OrigemDado.Calculado, "INSCRICAO", VinculoDeDado.De(MecanismoDoVinculo.RegraDeDerivacao, "REGRA")),
        Dado("RENDA_TOTAL", OrigemDado.Calculado, "INSCRICAO", VinculoDeDado.De(MecanismoDoVinculo.ResumoDeGrupo, "RENDA_DE_MEMBRO")),
    ];

    [Fact(DisplayName = "A fase do catálogo de cada dado é o ponto de resolução dele")]
    public void FaseDoCatalogo_EOPontoDeResolucao()
    {
        CatalogoDosDadosCitados catalogo = CatalogoDosDadosCitadosDoVivo.De(Vivo);

        catalogo.FaseDoCatalogoPorDado.Should().BeEquivalentTo(new Dictionary<string, string>
        {
            ["DATA_NASCIMENTO"] = "INSCRICAO",
            ["FAIXA_ETARIA"] = "INSCRICAO",
            ["NOTA_EXTERNA"] = "HABILITACAO",
            ["RENDA_DE_MEMBRO"] = "INSCRICAO",
            ["RENDA_TOTAL"] = "INSCRICAO",
            ["REGRA"] = "INSCRICAO",
        });
    }

    [Fact(DisplayName = "Os declarados e os de integração saem da origem do dado; o calculado não é nenhum dos dois")]
    public void DeclaradosEDeIntegracao_SaemDaOrigemDoDado()
    {
        CatalogoDosDadosCitados catalogo = CatalogoDosDadosCitadosDoVivo.De(Vivo);

        catalogo.DadosDeclarados.Should().BeEquivalentTo("DATA_NASCIMENTO", "RENDA_DE_MEMBRO");
        catalogo.DadosDeIntegracao.Should().BeEquivalentTo("NOTA_EXTERNA");
    }

    [Fact]
    public void DadosCalculados_EOsQueExigemCalculo_SeguemOrigemEVinculo()
    {
        CatalogoDosDadosCitados catalogo = CatalogoDosDadosCitadosDoVivo.De(Vivo);

        catalogo.DadosCalculados.Should().BeEquivalentTo("FAIXA_ETARIA", "RENDA_TOTAL", "REGRA");
        catalogo.DadosQueExigemCalculo.Should().BeEquivalentTo("FAIXA_ETARIA", "REGRA");
    }

    [Fact(DisplayName = "O resumo de grupo depende do dado de membro e o derivado do sistema, dos dados que o mecanismo declara")]
    public void Dependencias_SaoAsDoAgregadoEDoDerivadoDoSistema()
    {
        CatalogoDosDadosCitados catalogo = CatalogoDosDadosCitadosDoVivo.De(Vivo);

        catalogo.DependenciasDosDerivados.Keys.Should().BeEquivalentTo("RENDA_TOTAL", "FAIXA_ETARIA");
        catalogo.DependenciasDosDerivados["RENDA_TOTAL"].Should().Equal("RENDA_DE_MEMBRO");
        catalogo.DependenciasDosDerivados["FAIXA_ETARIA"].Should().Equal("DATA_NASCIMENTO");
    }

    [Fact(DisplayName = "O derivado do sistema que o catálogo não traz não entra nas dependências")]
    public void DerivadoDoSistemaForaDoCatalogo_NaoEntra()
    {
        CatalogoDosDadosCitados catalogo = CatalogoDosDadosCitadosDoVivo.De([.. Vivo.Where(static dado => dado.Codigo != "FAIXA_ETARIA")]);

        catalogo.DependenciasDosDerivados.Keys.Should().Equal("RENDA_TOTAL");
    }

    [Fact(DisplayName = "O catálogo vazio dá a visão vazia")]
    public void CatalogoVazio_DaAVisaoVazia()
    {
        CatalogoDosDadosCitados catalogo = CatalogoDosDadosCitadosDoVivo.De([]);

        catalogo.FaseDoCatalogoPorDado.Should().BeEmpty();
        catalogo.DadosDeclarados.Should().BeEmpty();
        catalogo.DadosDeIntegracao.Should().BeEmpty();
        catalogo.DependenciasDosDerivados.Should().BeEmpty();
    }
}
