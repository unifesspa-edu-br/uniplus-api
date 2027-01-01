namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Services;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Cenarios;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static CenariosDeComprovacao;

/// <summary>Verifica a exigência de que falta um dado para saber se ela se aplica à pessoa candidata (UNI-REQ-0070).</summary>
public sealed class ExigenciaIndeterminadaNaComprovacaoTests
{
    [Theory(DisplayName = "Indeterminada e aceita está atendida, sozinha ou em grupo de alternativas")]
    [InlineData(false)]
    [InlineData(true)]
    public void Aceita_EstaAtendida(bool emGrupo)
    {
        DocumentoExigido documento = Indeterminado(obrigatorio: true);
        RegraDeComprovacao regra = Regra(documento, emGrupo);

        ResultadoDaComprovacao resultado = AvaliadorDaComprovacao.Resolver(
            Regras(regra), SemDados, (avaliada, _, _) => avaliada.DocumentoExigido == documento).Value!;

        resultado.SituacoesPorRegra[regra.Id].Should().Be(SituacaoDaComprovacao.Cumprida);
        resultado.SituacoesPorExigencia[documento.Id].Should().Be(StatusResolucaoExigencia.Cumprida);
        resultado.RegrasNaoAtendidas.Should().BeEmpty();
    }

    [Theory(DisplayName = "Indeterminada e não aceita conta quando é obrigatória e não conta quando é facultativa, sozinha ou em grupo")]
    [InlineData(true, false)]
    [InlineData(true, true)]
    [InlineData(false, false)]
    [InlineData(false, true)]
    public void NaoAceita_ContaSeObrigatoria(bool obrigatorio, bool emGrupo)
    {
        RegraDeComprovacao regra = Regra(Indeterminado(obrigatorio), emGrupo);

        VerificarQueAguardaDados(AvaliadorDaComprovacao.Resolver(Regras(regra), SemDados, static (_, _, _) => false).Value!, regra, conta: obrigatorio);
        VerificarQueAguardaDados(Resolver(Regras(regra)).Value!, regra, conta: obrigatorio);
    }

    [Theory(DisplayName = "A obrigatória que aguarda dados de outra fase não conta, sozinha ou em grupo com uma facultativa que falta")]
    [InlineData(false)]
    [InlineData(true)]
    public void QueAguardaOutraFase_NaoConta(bool emGrupo)
    {
        DocumentoExigido documento = Indeterminado(obrigatorio: true);
        RegraDeComprovacao regra = Regra(documento, emGrupo);

        ResultadoDaComprovacao resultado = AvaliadorDaComprovacao.Resolver(
            Regras(regra), SemDados, static (_, _, _) => false, null, ExigenciasQueAguardamDados.DeTodasAsPessoas([documento.Id])).Value!;

        resultado.RegrasComConsequenciaAdiada.Should().Equal(regra.EnumerarRegraEItens().Single(item => item.DocumentoExigido == documento).Id);
        resultado.RegrasNaoAtendidas.Should().NotContain(static naoAtendida => naoAtendida.ContaParaOResultado());
    }

    [Fact(DisplayName = "No grupo que se repete, a obrigatória que aguarda dados de outra fase fica fora da lista de cada ocorrência")]
    public void QueAguardaOutraFase_ForaDaListaDaOcorrencia()
    {
        DocumentoExigido queAguarda = Indeterminado(obrigatorio: true);
        DocumentoExigido facultativo = Documento(obrigatorio: false, []);
        RegraDeComprovacao daFamilia = RegraDeComprovacao.CriarRegraDeDocumento(queAguarda, 0, grupoDoFormularioParaRepeticao: "FAMILIA").Value!;

        ResultadoDaComprovacao resultado = AvaliadorDaComprovacao.Resolver(Regras(BastaUm(daFamilia, RegraDe(facultativo))), SemDados,
            static (_, _, _) => false, OcorrenciasDe("FAMILIA", Ocorrencia("m1"), Ocorrencia("m2")), ExigenciasQueAguardamDados.DeTodasAsPessoas([queAguarda.Id])).Value!;

        resultado.RegrasNaoAtendidas.Should().ContainSingle().Which.AlternativasNaoAtendidas.Should().Equal(facultativo);
    }

    [Theory(DisplayName = "Pelo envio, o documento enviado não atende a exigência indeterminada")]
    [InlineData(false)]
    [InlineData(true)]
    public void PeloEnvio_ContinuaAguardandoDados(bool emGrupo)
    {
        DocumentoExigido documento = Indeterminado(obrigatorio: true);
        RegraDeComprovacao regra = Regra(documento, emGrupo);

        ResultadoDaComprovacao resultado = Resolver(Regras(regra), apresentacoes: Apresenta(documento)).Value!;

        resultado.SituacoesPorExigencia[documento.Id].Should().Be(StatusResolucaoExigencia.AguardandoDados);
        VerificarQueAguardaDados(resultado, regra, conta: true);
    }

    private static void VerificarQueAguardaDados(ResultadoDaComprovacao resultado, RegraDeComprovacao regra, bool conta)
    {
        RegraNaoAtendida naoAtendida = resultado.RegrasNaoAtendidas.Should().ContainSingle().Subject;
        naoAtendida.Regra.Should().BeSameAs(regra);
        naoAtendida.Situacao.Should().Be(SituacaoDaComprovacao.AguardandoDados);
        naoAtendida.ContaParaOResultado().Should().Be(conta);
    }

    private static RegraDeComprovacao Regra(DocumentoExigido documento, bool emGrupo) =>
        emGrupo ? BastaUm(RegraDe(documento), RegraDe(Documento(obrigatorio: false, []))) : RegraDe(documento);

    private static RegraDeComprovacao RegraDe(DocumentoExigido documento) => RegraDeComprovacao.CriarRegraDeDocumento(documento, 0).Value!;

    private static RegraDeComprovacao BastaUm(params RegraDeComprovacao[] itens) =>
        RegraDeComprovacao.CriarGrupo(new(FormaDeComprovacao.QuantidadeMinimaDeItens, null, null), 0, [], itens).Value!;

    private static DocumentoExigido Indeterminado(bool obrigatorio) =>
        Documento(obrigatorio, [CondicaoGatilho.Criar(0, "DADO_NAO_INFORMADO", Operador.Igual, JsonSerializer.SerializeToElement(true)).Value!]);

    private static DocumentoExigido Documento(bool obrigatorio, IReadOnlyList<CondicaoGatilho> condicoes) => new DocumentoExigidoBuilder().NaFase(FaseId)
        .ComAplicabilidade(new(condicoes.Count > 0 ? Aplicabilidade.Condicional : Aplicabilidade.Geral, condicoes))
        .ComIndeferimento(new(obrigatorio, null, [])).Construir();
}
