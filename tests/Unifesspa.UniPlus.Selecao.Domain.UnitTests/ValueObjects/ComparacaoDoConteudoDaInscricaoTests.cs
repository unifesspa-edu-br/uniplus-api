namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ValueObjects;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class ComparacaoDoConteudoDaInscricaoTests
{
    [Theory]
    [InlineData(TipoDoValorDeResposta.Municipio, null, false, "\"1504208\"", "{\"codigo\":\"1504208\",\"rotulo\":\"Marabá\"}", true)]
    [InlineData(TipoDoValorDeResposta.Municipio, null, false, "\"1504208\"", "\"1504307\"", false)]
    [InlineData(TipoDoValorDeResposta.Endereco, null, false, "{\"cidade\":{\"codigoIbge\":\"1\",\"nome\":\"Cidade\",\"uf\":\"PA\"}}", "{\"complemento\":null,\"cidade\":{\"codigoIbge\":\"1\",\"uf\":\"PA\"}}", true)]
    [InlineData(TipoDoValorDeResposta.Endereco, null, false, "{\"cep\":\"68500-000\"}", "{\"cep\":\"68500000\"}", true)]
    [InlineData(TipoDoValorDeResposta.Endereco, null, false, "{\"cidade\":{\"codigoIbge\":\"1\"}}", "{\"cidade\":{\"codigoIbge\":\"2\"}}", false)]
    [InlineData(TipoDoValorDeResposta.Numero, null, false, "18", "18.0", true)]
    [InlineData(TipoDoValorDeResposta.Data, null, false, "\"2001-03-09\"", "\"2001-03-09\"", true)]
    [InlineData(TipoDoValorDeResposta.Texto, null, false, "\"Ana \"", "\"Ana\"", false)]
    [InlineData(TipoDoValorDeResposta.Texto, "TELEFONE", false, "\"(94) 99999-9999\"", "\"94999999999\"", true)]
    [InlineData(TipoDoValorDeResposta.Texto, "CEP", false, "\"68500-000\"", "\"68500000\"", true)]
    [InlineData(TipoDoValorDeResposta.Texto, "CPF", false, "\"000.000.001-91\"", "\"00000000191\"", true)]
    [InlineData(TipoDoValorDeResposta.Texto, null, false, "\"0012\"", "\"12\"", false)]
    [InlineData(TipoDoValorDeResposta.SimOuNao, null, false, "true", "false", false)]
    [InlineData(TipoDoValorDeResposta.Opcao, null, true, "[\"A\",\"B\"]", "[\"B\",\"A\"]", false)]
    [InlineData(TipoDoValorDeResposta.Opcao, null, true, "[\"A\",\"A\"]", "[\"A\"]", false)]
    [InlineData(TipoDoValorDeResposta.Opcao, null, true, "[]", null, true)]
    [InlineData(TipoDoValorDeResposta.Texto, null, false, "\"\"", null, false)]
    public void MesmoConteudo_RespostasEmCadaNivel_AplicaRegra(TipoDoValorDeResposta tipo, string? formato, bool multiplo, string? a, string? b, bool igual)
    {
        ComparacaoDoConteudoDaInscricao comparacao = new(new Dictionary<string, DefinicaoDaResposta> { ["CAMPO"] = new(tipo, multiplo, false, formato) });
        comparacao.MesmoConteudo(Preenchimento(a, false), Preenchimento(b, false)).Should().Be(igual);
        comparacao.MesmoConteudo(Preenchimento(a, true), Preenchimento(b, true)).Should().Be(igual);
    }

    [Fact]
    public void MesmoConteudo_GrupoVazioEAusente_SaoIguaisNosDoisSentidos()
    {
        ComparacaoDoConteudoDaInscricao comparacao = new(new Dictionary<string, DefinicaoDaResposta>());
        PreenchimentoDoCandidato ausente = Preenchimento(null, false);
        PreenchimentoDoCandidato vazio = ausente.ComGrupos(new Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>> { ["GRUPO"] = [] });
        comparacao.MesmoConteudo(vazio, ausente).Should().BeTrue();
        comparacao.MesmoConteudo(ausente, vazio).Should().BeTrue();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void MesmoConteudo_GrupoVazioOuAusenteEGrupoComOcorrencia_SaoDiferentes(bool vazio)
    {
        ComparacaoDoConteudoDaInscricao comparacao = new(new Dictionary<string, DefinicaoDaResposta>());
        PreenchimentoDoCandidato anterior = Preenchimento(null, false);
        if (vazio) anterior = anterior.ComGrupos(new Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>> { ["GRUPO"] = [] });
        PreenchimentoDoCandidato posterior = Preenchimento("\"resposta\"", true);
        comparacao.MesmoConteudo(anterior, posterior).Should().BeFalse();
        comparacao.MesmoConteudo(posterior, anterior).Should().BeFalse();
    }

    [Fact]
    public void MesmoConteudo_OcorrenciasComOrdemOuIdentificadorDiferente_SaoDiferentes()
    {
        ComparacaoDoConteudoDaInscricao comparacao = new(new Dictionary<string, DefinicaoDaResposta>());
        PreenchimentoDoCandidato primeiro = ComOcorrencias("1", "2");
        comparacao.MesmoConteudo(primeiro, ComOcorrencias("2", "1")).Should().BeFalse();
        comparacao.MesmoConteudo(primeiro, ComOcorrencias("1", "3")).Should().BeFalse();
    }

    [Fact]
    public void MesmoConteudo_AceiteComVersaoOuHashDiferente_SaoDiferentes()
    {
        ComparacaoDoConteudoDaInscricao comparacao = new(new Dictionary<string, DefinicaoDaResposta>());
        Guid versao = Guid.Parse("11111111-1111-1111-1111-111111111111");
        PreenchimentoDoCandidato primeiro = Preenchimento(null, false).ComAceites([new("F", "T", versao, "a")]);
        comparacao.MesmoConteudo(primeiro, primeiro.ComAceites([new("F", "T", versao, "b")])).Should().BeFalse();
        comparacao.MesmoConteudo(primeiro, primeiro.ComAceites([new("F", "T", Guid.Empty, "a")])).Should().BeFalse();
    }

    [Fact]
    public void MesmoConteudo_AceitesEmOutraOrdem_SaoDiferentes()
    {
        ComparacaoDoConteudoDaInscricao comparacao = new(new Dictionary<string, DefinicaoDaResposta>());
        AceiteDeTermo primeiro = new("F", "A", Guid.Empty, "a");
        AceiteDeTermo segundo = new("F", "B", Guid.Empty, "b");
        PreenchimentoDoCandidato preenchimento = Preenchimento(null, false);
        comparacao.MesmoConteudo(preenchimento.ComAceites([primeiro, segundo]), preenchimento.ComAceites([segundo, primeiro])).Should().BeFalse();
    }

    [Fact]
    public void MesmoConteudo_OpcoesDeCursoTrocadas_SaoDiferentes()
    {
        ComparacaoDoConteudoDaInscricao comparacao = new(new Dictionary<string, DefinicaoDaResposta>());
        Guid curso = Guid.Parse("11111111-1111-1111-1111-111111111111");
        PreenchimentoDoCandidato preenchimento = Preenchimento(null, false);
        comparacao.MesmoConteudo(preenchimento.ComOpcoes(OpcoesDeCursoDaInscricao.Reidratar(curso, null)),
            preenchimento.ComOpcoes(OpcoesDeCursoDaInscricao.Reidratar(null, curso))).Should().BeFalse();
    }

    [Fact]
    public void MesmoConteudo_AposMesclagemDeOmissaoOuRemocao_ConsideraResultado()
    {
        ComparacaoDoConteudoDaInscricao comparacao = new(new Dictionary<string, DefinicaoDaResposta>());
        PreenchimentoDoCandidato original = Preenchimento("\"Ana\"", false);
        PreenchimentoDoCandidato omitido = original.MescladoCom(Preenchimento(null, false));
        PreenchimentoDoCandidato removido = original.MescladoCom(Preenchimento("null", false));
        comparacao.MesmoConteudo(original, omitido).Should().BeTrue();
        comparacao.MesmoConteudo(original, removido).Should().BeFalse();
    }

    private static PreenchimentoDoCandidato Preenchimento(string? json, bool grupo)
    {
        Dictionary<string, JsonElement> respostas = json is null ? [] : new() { ["CAMPO"] = JsonSerializer.Deserialize<JsonElement>(json) };
        Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>> grupos = grupo ? new() { ["GRUPO"] = [new("1", respostas)] } : [];
        return PreenchimentoDoCandidato.Criar(OpcoesDeCursoDaInscricao.Reidratar(null, null), grupo ? new Dictionary<string, JsonElement>() : respostas, grupos, []);
    }

    private static PreenchimentoDoCandidato ComOcorrencias(string a, string b) => Preenchimento(null, false).ComGrupos(
        new Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>> { ["GRUPO"] = [new(a, new Dictionary<string, JsonElement>()), new(b, new Dictionary<string, JsonElement>())] });
}
