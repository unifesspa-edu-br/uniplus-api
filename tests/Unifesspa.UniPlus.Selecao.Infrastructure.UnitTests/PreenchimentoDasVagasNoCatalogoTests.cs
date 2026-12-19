namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Configuracao.Infrastructure.Persistence.Seed;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Vagas;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Seed;

public sealed class PreenchimentoDasVagasNoCatalogoTests
{
    [Theory]
    [InlineData("DISTRIBUICAO_LEI_12711", "OCUPACAO_LEI_12711", "QUADRO_REMANEJAMENTO_LEI_12711")]
    [InlineData("DISTRIBUICAO_LEI_12711_COM_AMPLA_CONCORRENCIA_E_PESSOA_COM_DEFICIENCIA", "OCUPACAO_LEI_12711_COM_AMPLA_CONCORRENCIA_E_PESSOA_COM_DEFICIENCIA", "QUADRO_REMANEJAMENTO_LEI_12711_COM_AMPLA_CONCORRENCIA_E_PESSOA_COM_DEFICIENCIA")]
    [InlineData("DISTRIBUICAO_COM_AMPLA_CONCORRENCIA_E_PESSOA_COM_DEFICIENCIA", "OCUPACAO_COM_AMPLA_CONCORRENCIA_E_PESSOA_COM_DEFICIENCIA", "QUADRO_REMANEJAMENTO_COM_AMPLA_CONCORRENCIA_E_PESSOA_COM_DEFICIENCIA")]
    [InlineData("DISTRIBUICAO_POR_ACRESCIMO_INDIGENA_E_QUILOMBOLA", "OCUPACAO_POR_ACRESCIMO_INDIGENA_E_QUILOMBOLA", "QUADRO_REMANEJAMENTO_POR_ACRESCIMO_INDIGENA_E_QUILOMBOLA")]
    public void Declaracoes_ConjuntosFechados_ContemAsMesmasModalidades(string distribuicao, string ocupacao, string quadro)
    {
        IReadOnlyList<string>? admitidas = ModalidadesAdmitidasDaDeclaracaoDaRegra.Extrair(Declaracao(distribuicao));
        IReadOnlyList<string>? ordem = DeclaracaoDoPreenchimentoNaRegra.OrdemDeOcupacao(Declaracao(ocupacao));
        IReadOnlyList<LinhaDoQuadroDeRemanejamento>? linhas = DeclaracaoDoPreenchimentoNaRegra.QuadroDeRemanejamento(Declaracao(quadro));
        ordem.Should().BeEquivalentTo(admitidas);
        linhas!.Select(linha => linha.ModalidadeCodigo).Should().BeEquivalentTo(admitidas);
    }

    [Theory]
    [InlineData("QUADRO_REMANEJAMENTO_LEI_12711")]
    [InlineData("QUADRO_REMANEJAMENTO_LEI_12711_COM_AMPLA_CONCORRENCIA_E_PESSOA_COM_DEFICIENCIA")]
    public void Declaracoes_QuadrosDaLei_MantemOrdemAnteriorComAmplaNoFim(string quadro)
    {
        JsonElement antiga = Declaracao("REMANEJAMENTO_ORDEM_LEI_12711");
        IReadOnlyList<LinhaDoQuadroDeRemanejamento> linhas = DeclaracaoDoPreenchimentoNaRegra.QuadroDeRemanejamento(Declaracao(quadro))!;
        foreach (JsonElement origem in antiga.GetProperty("ordens").EnumerateArray())
        {
            IEnumerable<string?> esperados = origem.GetProperty("destinos").EnumerateArray().Select(item => item.GetString()).Append("AC");
            linhas.Single(linha => linha.ModalidadeCodigo == origem.GetProperty("origem").GetString()).Destinos.Should().Equal(esperados);
        }
    }

    [Fact]
    public void Declaracoes_LeiComAmplaEPessoaComDeficiencia_ColocaPessoaComDeficienciaAposAmpla()
    {
        IReadOnlyList<string>? ordem = DeclaracaoDoPreenchimentoNaRegra.OrdemDeOcupacao(Declaracao("OCUPACAO_LEI_12711_COM_AMPLA_CONCORRENCIA_E_PESSOA_COM_DEFICIENCIA"));
        ordem!.Take(2).Should().Equal("AC", "AC_PCD");
    }

    [Fact]
    public void Declaracoes_ConjuntosAbertos_NaoFixamOrdemNemQuadro()
    {
        DeclaracaoDoPreenchimentoNaRegra.OrdemDeOcupacao(Declaracao("OCUPACAO_NA_ORDEM_DECLARADA")).Should().BeNull();
        DeclaracaoDoPreenchimentoNaRegra.QuadroDeRemanejamento(Declaracao("QUADRO_REMANEJAMENTO_DO_CADASTRO_DAS_MODALIDADES")).Should().BeNull();
    }

    [Fact]
    public void Declaracoes_RegrasSemeadas_SaoLidas()
    {
        RegraCatalogoSeedItem[] regras = RegraCatalogoSeed.Itens.Where(item => item.Tipo is TipoRegra.RegraOcupacaoVagas or TipoRegra.RegraQuadroRemanejamento).ToArray();
        regras.Should().HaveCount(10);
        regras.Where(item => !item.DeclaracaoDaRegraJson.Contains(":null")).Should().OnlyContain(item =>
            DeclaracaoDoPreenchimentoNaRegra.OrdemDeOcupacao(Declaracao(item.Codigo)) != null ||
            DeclaracaoDoPreenchimentoNaRegra.QuadroDeRemanejamento(Declaracao(item.Codigo)) != null);
    }

    [Fact]
    public void Declaracoes_FormatoInvalido_RecusaListas()
    {
        using JsonDocument documento = JsonDocument.Parse("""{"ordem_de_ocupacao":[1],"quadro_de_remanejamento":[{"modalidade":"AC","destinos":[1]}]}""");
        DeclaracaoDoPreenchimentoNaRegra.OrdemDeOcupacao(documento.RootElement).Should().BeNull();
        DeclaracaoDoPreenchimentoNaRegra.QuadroDeRemanejamento(documento.RootElement).Should().BeNull();
    }

    [Theory]
    [InlineData("AC", "QUADRO_REMANEJAMENTO_LEI_12711")]
    [InlineData("AC_PCD", "QUADRO_REMANEJAMENTO_COM_AMPLA_CONCORRENCIA_E_PESSOA_COM_DEFICIENCIA")]
    [InlineData("AC_I", "QUADRO_REMANEJAMENTO_POR_ACRESCIMO_INDIGENA_E_QUILOMBOLA")]
    [InlineData("AC_Q", "QUADRO_REMANEJAMENTO_POR_ACRESCIMO_INDIGENA_E_QUILOMBOLA")]
    public void Declaracoes_DestinosEspeciais_ConferemComCadastro(string codigo, string quadro)
    {
        ModalidadeSeedItem modalidade = ModalidadeSeed.Itens.Single(item => item.Codigo == codigo);
        LinhaDoQuadroDeRemanejamento linha = DeclaracaoDoPreenchimentoNaRegra.QuadroDeRemanejamento(Declaracao(quadro))!.Single(item => item.ModalidadeCodigo == codigo);
        string? destino = modalidade.RemanejamentoParametros.Destino ?? modalidade.RemanejamentoParametros.Par;
        linha.Destinos.Should().Equal(destino is null ? [] : new[] { destino });
    }

    private static JsonElement Declaracao(string codigo)
    {
        RegraCatalogoSeedItem item = RegraCatalogoSeed.Itens.Single(regra => regra.Codigo == codigo && regra.Versao == RegraCatalogoSeed.VersaoV1);
        using JsonDocument documento = JsonDocument.Parse(item.DeclaracaoDaRegraJson);
        return documento.RootElement.Clone();
    }
}
