namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Fatos;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// A visão do catálogo vivo para as conferências das regras: a fase de cada fato, os declarados, os de integração e as
/// dependências dos derivados que o próprio catálogo registra.
/// </summary>
public sealed class CatalogoDosFatosCitadosDoVivoTests
{
    private static FatoCandidatoView Fato(string codigo, OrigemFato origem, string fase, string? binding = null) =>
        CatalogoDoConjuntoBasico.Fatos[0] with
        {
            Codigo = codigo,
            Origem = CodigoComRotulo<OrigemFato>.De(origem),
            PontoResolucao = fase,
            Binding = binding ?? VinculoDeFato.De(MecanismoDoVinculo.CampoFormulario, codigo),
        };

    private static readonly FatoCandidatoView[] Vivo =
    [
        Fato("DATA_NASCIMENTO", OrigemFato.Declarado, "INSCRICAO"),
        Fato("FAIXA_ETARIA", OrigemFato.Calculado, "INSCRICAO", VinculoDeFato.De(MecanismoDoVinculo.AtributoCandidato, "FAIXA_ETARIA")),
        Fato("NOTA_EXTERNA", OrigemFato.Integracao, "HABILITACAO", VinculoDeFato.De(MecanismoDoVinculo.Integracao, "SIGAA")),
        Fato("RENDA_DE_MEMBRO", OrigemFato.Declarado, "INSCRICAO"),
        Fato("RENDA_TOTAL", OrigemFato.Calculado, "INSCRICAO", VinculoDeFato.De(MecanismoDoVinculo.ResumoDeGrupo, "RENDA_DE_MEMBRO")),
    ];

    [Fact(DisplayName = "A fase do catálogo de cada fato é o ponto de resolução dele")]
    public void FaseDoCatalogo_EOPontoDeResolucao()
    {
        CatalogoDosFatosCitados catalogo = CatalogoDosFatosCitadosDoVivo.De(Vivo);

        catalogo.FaseDoCatalogoPorFato.Should().BeEquivalentTo(new Dictionary<string, string>
        {
            ["DATA_NASCIMENTO"] = "INSCRICAO",
            ["FAIXA_ETARIA"] = "INSCRICAO",
            ["NOTA_EXTERNA"] = "HABILITACAO",
            ["RENDA_DE_MEMBRO"] = "INSCRICAO",
            ["RENDA_TOTAL"] = "INSCRICAO",
        });
    }

    [Fact(DisplayName = "Os declarados e os de integração saem da origem do fato; o calculado não é nenhum dos dois")]
    public void DeclaradosEDeIntegracao_SaemDaOrigemDoFato()
    {
        CatalogoDosFatosCitados catalogo = CatalogoDosFatosCitadosDoVivo.De(Vivo);

        catalogo.FatosDeclarados.Should().BeEquivalentTo("DATA_NASCIMENTO", "RENDA_DE_MEMBRO");
        catalogo.FatosDeIntegracao.Should().BeEquivalentTo("NOTA_EXTERNA");
    }

    [Fact(DisplayName = "O resumo de grupo depende do fato de membro e o derivado do sistema, dos fatos que o mecanismo declara")]
    public void Dependencias_SaoAsDoAgregadoEDoDerivadoDoSistema()
    {
        CatalogoDosFatosCitados catalogo = CatalogoDosFatosCitadosDoVivo.De(Vivo);

        catalogo.DependenciasDosDerivados.Keys.Should().BeEquivalentTo("RENDA_TOTAL", "FAIXA_ETARIA");
        catalogo.DependenciasDosDerivados["RENDA_TOTAL"].Should().Equal("RENDA_DE_MEMBRO");
        catalogo.DependenciasDosDerivados["FAIXA_ETARIA"].Should().Equal("DATA_NASCIMENTO");
    }

    [Fact(DisplayName = "O derivado do sistema que o catálogo não traz não entra nas dependências")]
    public void DerivadoDoSistemaForaDoCatalogo_NaoEntra()
    {
        CatalogoDosFatosCitados catalogo = CatalogoDosFatosCitadosDoVivo.De([.. Vivo.Where(static fato => fato.Codigo != "FAIXA_ETARIA")]);

        catalogo.DependenciasDosDerivados.Keys.Should().Equal("RENDA_TOTAL");
    }

    [Fact(DisplayName = "O catálogo vazio dá a visão vazia")]
    public void CatalogoVazio_DaAVisaoVazia()
    {
        CatalogoDosFatosCitados catalogo = CatalogoDosFatosCitadosDoVivo.De([]);

        catalogo.FaseDoCatalogoPorFato.Should().BeEmpty();
        catalogo.FatosDeclarados.Should().BeEmpty();
        catalogo.FatosDeIntegracao.Should().BeEmpty();
        catalogo.DependenciasDosDerivados.Should().BeEmpty();
    }
}
