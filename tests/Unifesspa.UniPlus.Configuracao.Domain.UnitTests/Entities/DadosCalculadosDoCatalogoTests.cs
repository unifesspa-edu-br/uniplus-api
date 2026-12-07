namespace Unifesspa.UniPlus.Configuracao.Domain.UnitTests.Entities;

using AwesomeAssertions;

using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Regras.ValueObjects;

public sealed class DadosCalculadosDoCatalogoTests
{
    [Fact]
    public void ConhecidoNaInscricao_DependeDeDadoConhecidoDepois_Recusa()
    {
        DadosCalculadosDoCatalogo catalogo = DadosCalculadosDoCatalogo.De([
            new DadoCalculadoDoCatalogo("PRIMEIRO", "Primeiro", "INSCRICAO", ["SEGUNDO"]),
            new DadoCalculadoDoCatalogo("SEGUNDO", "Segundo", "INSCRICAO", ["TERCEIRO"]),
            new DadoCalculadoDoCatalogo("TERCEIRO", "Terceiro", "RESULTADO_FINAL", []),
        ]);

        catalogo.ConhecidoNaInscricao("PRIMEIRO").Should().BeFalse();
        catalogo.ConhecidoNaInscricao("CAMPO_COLETADO").Should().BeTrue();
    }

    [Fact]
    public void Buscar_EgressoCalculadoPorRegra_DevolveDadosCitadosSemRepeticao()
    {
        DadosCalculadosDoCatalogo catalogo = DadosCalculadosDoCatalogo.De([
            ("EGRESSO_ESCOLA_PUBLICA", "Egresso", "INSCRICAO", "REGRA_DE_CALCULO:EGRESSO_ESCOLA_PUBLICA", OrigemEscolar.RegrasDoEgresso),
        ]);
        catalogo.Buscar("EGRESSO_ESCOLA_PUBLICA")!.Dependencias.Should().BeEquivalentTo("FORMA_CONCLUSAO_EM", "ONDE_CURSOU_EM");
    }

    [Fact]
    public void Buscar_OpcaoPelasCotasCalculadaPorRegra_DevolveDadosCitadosSemRepeticao()
    {
        DadosCalculadosDoCatalogo catalogo = DadosCalculadosDoCatalogo.De([
            ("OPTOU_PELAS_COTAS_DA_LEI", "Opção", "INSCRICAO", "REGRA_DE_CALCULO:OPTOU_PELAS_COTAS_DA_LEI", OpcaoPelasCotasDaLei.RegrasDaOpcao),
        ]);
        catalogo.Buscar("OPTOU_PELAS_COTAS_DA_LEI")!.Dependencias.Should().BeEquivalentTo("EGRESSO_ESCOLA_PUBLICA", "CONCORRER_EP");
    }

    [Fact]
    public void Buscar_IdadeCalculadaPeloSistema_DevolveDataDeNascimento()
    {
        DadosCalculadosDoCatalogo catalogo = DadosCalculadosDoCatalogo.De([
            ("IDADE_NA_DATA_DO_ENVIO", "Idade", "INSCRICAO", "ATRIBUTO_CANDIDATO:IDADE_NA_DATA_DO_ENVIO", (IReadOnlyList<RegraDerivacao>)[]),
        ]);
        catalogo.Buscar("IDADE_NA_DATA_DO_ENVIO")!.Dependencias.Should().Equal("DATA_NASCIMENTO");
    }

    [Fact]
    public void Buscar_ResumoDeGrupo_DevolveCampoResumido()
    {
        DadosCalculadosDoCatalogo catalogo = DadosCalculadosDoCatalogo.De([
            ("RESUMO", "Resumo", "INSCRICAO", "RESUMO_DE_GRUPO:MEMBRO", (IReadOnlyList<RegraDerivacao>)[]),
        ]);
        catalogo.Buscar("RESUMO")!.Dependencias.Should().Equal("MEMBRO");
    }

    [Fact]
    public void Buscar_DadoColetado_DevolveNulo()
    {
        DadosCalculadosDoCatalogo catalogo = DadosCalculadosDoCatalogo.De([
            ("COLETADO", "Coletado", "INSCRICAO", "CAMPO_FORMULARIO:COLETADO", (IReadOnlyList<RegraDerivacao>)[]),
        ]);
        catalogo.Buscar("COLETADO").Should().BeNull();
    }

    [Fact]
    public void Buscar_RegraSemDadosCitados_DevolveListaVazia()
    {
        RegraDerivacao regra = RegraDerivacao.CriarBooleana(PredicadoDnf.CriarDeCondicoesAgrupadas([]).Value!);
        DadosCalculadosDoCatalogo catalogo = DadosCalculadosDoCatalogo.De([
            ("CALCULADO", "Calculado", "INSCRICAO", "REGRA_DE_CALCULO:CALCULADO", (IReadOnlyList<RegraDerivacao>)[regra]),
        ]);
        catalogo.Buscar("CALCULADO")!.Dependencias.Should().BeEmpty();
    }
}
