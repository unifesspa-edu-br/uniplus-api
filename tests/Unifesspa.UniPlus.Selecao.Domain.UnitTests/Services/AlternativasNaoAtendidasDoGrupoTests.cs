namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Services;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Cenarios;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static CenariosDeComprovacao;

/// <summary>Verifica quais documentos faltam em cada grupo de alternativas não atendido e se a falta muda o resultado.</summary>
public sealed class AlternativasNaoAtendidasDoGrupoTests
{
    private const string Condicao = "DADO_X";

    [Fact(DisplayName = "A alternativa obrigatória que não se aplica à pessoa candidata não faz o grupo contar")]
    public void ObrigatoriaQueNaoSeAplica_NaoConta()
    {
        DocumentoExigido facultativa = Documento(obrigatorio: false);
        RegraDeComprovacao grupo = BastaUm(RegraDe(Documento(obrigatorio: true, condicional: true)), RegraDe(facultativa));

        RegraNaoAtendida naoAtendida = Resolver(Regras(grupo), Dados(Condicao, valor: false)).Value!.RegrasNaoAtendidas.Should().ContainSingle().Subject;

        naoAtendida.AlternativasNaoAtendidas.Should().Equal(facultativa);
        naoAtendida.ContaParaOResultado().Should().BeFalse();
    }

    [Fact(DisplayName = "A alternativa obrigatória pendente faz o grupo contar")]
    public void ObrigatoriaPendente_Conta()
    {
        DocumentoExigido obrigatoria = Documento(obrigatorio: true, condicional: true);
        DocumentoExigido facultativa = Documento(obrigatorio: false);

        RegraNaoAtendida naoAtendida = Resolver(Regras(BastaUm(RegraDe(obrigatoria), RegraDe(facultativa))), Dados(Condicao, valor: true))
            .Value!.RegrasNaoAtendidas.Should().ContainSingle().Subject;

        naoAtendida.AlternativasNaoAtendidas.Should().BeEquivalentTo([obrigatoria, facultativa]);
        naoAtendida.ContaParaOResultado().Should().BeTrue();
    }

    [Fact(DisplayName = "Cada ocorrência do grupo repetido tem a própria lista de alternativas não atendidas")]
    public void GrupoRepetido_ListaPorOcorrencia()
    {
        DocumentoExigido obrigatoria = Documento(obrigatorio: true, condicional: true);
        DocumentoExigido facultativa = Documento(obrigatorio: false);
        RegraDeComprovacao grupo = Grupo(FormaDeComprovacao.QuantidadeMinimaDeItens, "FAMILIA", RegraDe(obrigatoria), RegraDe(facultativa));

        IReadOnlyList<RegraNaoAtendida> naoAtendidas = Resolver(Regras(grupo), ocorrencias: Familia()).Value!.RegrasNaoAtendidas;

        naoAtendidas.Select(static naoAtendida => (naoAtendida.OcorrenciaId, naoAtendida.ContaParaOResultado())).Should().Equal(("m1", true), ("m2", false));
        naoAtendidas[0].AlternativasNaoAtendidas.Should().BeEquivalentTo([obrigatoria, facultativa]);
        naoAtendidas[1].AlternativasNaoAtendidas.Should().Equal(facultativa);
    }

    [Fact(DisplayName = "O grupo contido já atendido não contribui com a alternativa obrigatória que não foi enviada")]
    public void GrupoContidoAtendido_NaoContribui()
    {
        DocumentoExigido enviada = Documento(obrigatorio: false);
        DocumentoExigido facultativa = Documento(obrigatorio: false);
        RegraDeComprovacao atendido = BastaUm(RegraDe(enviada), RegraDe(Documento(obrigatorio: true)));
        RegraDeComprovacao grupo = PeloMenos(2, atendido, RegraDe(facultativa));

        RegraNaoAtendida naoAtendida = Resolver(Regras(grupo), apresentacoes: Apresenta(enviada)).Value!.RegrasNaoAtendidas.Should().ContainSingle().Subject;

        naoAtendida.AlternativasNaoAtendidas.Should().Equal(facultativa);
        naoAtendida.ContaParaOResultado().Should().BeFalse();
    }

    [Fact(DisplayName = "O grupo contido não atendido contribui só com os documentos que faltam nele")]
    public void GrupoContidoNaoAtendido_ContribuiComOsQueFaltam()
    {
        DocumentoExigido facultativa = Documento(obrigatorio: false);
        DocumentoExigido enviada = Documento(obrigatorio: true);
        DocumentoExigido faltante = Documento(obrigatorio: true);
        RegraDeComprovacao contido = Grupo(FormaDeComprovacao.TodosOsItens, null, RegraDe(enviada), RegraDe(faltante));

        RegraNaoAtendida naoAtendida = Resolver(Regras(BastaUm(RegraDe(facultativa), contido)), apresentacoes: Apresenta(enviada))
            .Value!.RegrasNaoAtendidas.Should().ContainSingle().Subject;

        naoAtendida.AlternativasNaoAtendidas.Should().BeEquivalentTo([facultativa, faltante]);
        naoAtendida.ContaParaOResultado().Should().BeTrue();
    }

    [Fact(DisplayName = "O grupo contido que se repete contribui uma vez com cada documento que falta em alguma ocorrência")]
    public void GrupoContidoRepetido_ContribuiSemRepetirDocumento()
    {
        DocumentoExigido condicional = Documento(obrigatorio: true, condicional: true);
        DocumentoExigido comum = Documento(obrigatorio: false);
        RegraDeComprovacao daFamilia = Grupo(FormaDeComprovacao.TodosOsItens, "FAMILIA", RegraDe(condicional), RegraDe(comum));

        RegraNaoAtendida naoAtendida = Resolver(Regras(BastaUm(daFamilia)), ocorrencias: Familia()).Value!.RegrasNaoAtendidas.Should().ContainSingle().Subject;

        naoAtendida.OcorrenciaId.Should().BeNull();
        naoAtendida.AlternativasNaoAtendidas.Should().BeEquivalentTo([condicional, comum]);
    }

    private static Dictionary<string, IReadOnlyList<OcorrenciaDoGrupo>> Familia() =>
        OcorrenciasDe("FAMILIA", Ocorrencia("m1", (Condicao, true)), Ocorrencia("m2", (Condicao, false)));

    private static DocumentoExigido Documento(bool obrigatorio, bool condicional = false) => new DocumentoExigidoBuilder().NaFase(FaseId)
        .ComAplicabilidade(condicional ? new(Aplicabilidade.Condicional, [CondicaoGatilho.Criar(0, Condicao, Operador.Igual, JsonSerializer.SerializeToElement(true)).Value!]) : new(Aplicabilidade.Geral, []))
        .ComIndeferimento(new(obrigatorio, null, [])).Construir();

    private static RegraDeComprovacao RegraDe(DocumentoExigido documento) => RegraDeComprovacao.CriarRegraDeDocumento(documento, 0).Value!;

    private static RegraDeComprovacao BastaUm(params RegraDeComprovacao[] itens) => Grupo(FormaDeComprovacao.QuantidadeMinimaDeItens, null, itens);

    private static RegraDeComprovacao PeloMenos(int quantidade, params RegraDeComprovacao[] itens) =>
        RegraDeComprovacao.CriarGrupo(new(FormaDeComprovacao.QuantidadeMinimaDeItens, quantidade, null), 0, [], itens).Value!;

    private static RegraDeComprovacao Grupo(FormaDeComprovacao forma, string? repeticao, params RegraDeComprovacao[] itens) =>
        RegraDeComprovacao.CriarGrupo(new(forma, null, null), 0, [], itens, repeticao).Value!;
}
