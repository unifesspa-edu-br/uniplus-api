namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Configuracao.Infrastructure.Persistence.Seed;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Vagas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Seed;
using Unifesspa.UniPlus.Testes.Compartilhado;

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

    [Theory]
    [InlineData("v1", new[] { "AC", "AC_PCD", "LI_EP", "LI_PCD", "LI_Q", "LI_PPI", "LB_EP", "LB_PCD", "LB_Q", "LB_PPI" })]
    [InlineData("v2", new[] { "AC", "LI_EP", "LI_PCD", "LI_Q", "LI_PPI", "LB_EP", "LB_PCD", "LB_Q", "LB_PPI", "AC_PCD" })]
    public void Declaracoes_LeiComAmplaEPessoaComDeficiencia_ConservaOrdemDaVersao(string versao, string[] esperada)
    {
        IReadOnlyList<string>? ordem = DeclaracaoDoPreenchimentoNaRegra.OrdemDeOcupacao(Declaracao("OCUPACAO_LEI_12711_COM_AMPLA_CONCORRENCIA_E_PESSOA_COM_DEFICIENCIA", versao));
        ordem.Should().Equal(esperada);
    }

    [Fact(DisplayName = "O remanejamento acontece na hora ou depois da 2ª opção, e nenhuma das duas regras tem parâmetro")]
    public void Declaracoes_RegraDoMomento_NaHoraEDepoisDaSegundaOpcao() =>
        RegraCatalogoSeed.Itens.Where(static item => item.Tipo == TipoRegra.RegraMomentoRemanejamento)
            .Select(static item => (item.Codigo, item.Versao, item.DeclaracaoDaRegraJson))
            .Should().Equal(("REMANEJAMENTO_NA_HORA", "v1", "{}"), ("REMANEJAMENTO_DEPOIS_DA_SEGUNDA_OPCAO", "v1", "{}"));

    [Fact(DisplayName = "As duas versões da ordem de alocação convivem, com o que cada uma faz da vaga que sobra")]
    public void Declaracoes_OrdemDeAlocacao_ConservaAPrimeiraVersao()
    {
        RegraCatalogoSeedItem[] versoes = [.. RegraCatalogoSeed.Itens.Where(static item => item.Tipo == TipoRegra.RegraOrdemAlocacao).OrderBy(static item => item.Versao)];

        versoes.Select(static item => (item.Codigo, item.Versao)).Should().Equal(
            ("ALOCACAO_PRIMEIRA_OPCAO_PRIORITARIA", "v1"), ("ALOCACAO_PRIMEIRA_OPCAO_PRIORITARIA", "v2"));
        versoes[0].InvariantesJson.Should().Contain("só a vaga que sobra depois do remanejamento vai à 2ª opção");
        versoes[1].InvariantesJson.Should().Contain("o remanejamento só alcança a vaga que sobra depois das duas opções");
    }

    [Fact]
    public void Declaracoes_AmplaEPessoaComDeficiencia_ConservaRegraOriginal()
    {
        RegraCatalogoSeedItem regra = RegraCatalogoSeed.Itens.Single(item => item.Id == Guid.Parse("d0a00000-0000-7000-8000-000000000044"));
        regra.Versao.Should().Be("v1");
        regra.BaseLegal.Should().Contain("17/12/2026");
        DeclaracaoDoPreenchimentoNaRegra.OrdemDeOcupacao(Declaracao(regra.Codigo, regra.Versao)).Should().Equal("AC", "AC_PCD");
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
        regras.Should().HaveCount(11);
        regras.Where(item => !item.DeclaracaoDaRegraJson.Contains(":null")).Should().OnlyContain(item =>
            DeclaracaoDoPreenchimentoNaRegra.OrdemDeOcupacao(Declaracao(item.Codigo, item.Versao)) != null ||
            DeclaracaoDoPreenchimentoNaRegra.QuadroDeRemanejamento(Declaracao(item.Codigo, item.Versao)) != null);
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

    [Fact]
    public void Conferir_RegrasSemeadas_RespeitaVersaoDaOrdemDeOcupacao()
    {
        RegraDoCatalogoCitada ocupacao = RegraSemeada("OCUPACAO_LEI_12711_COM_AMPLA_CONCORRENCIA_E_PESSOA_COM_DEFICIENCIA", "v2");
        RegraDoCatalogoCitada quadro = RegraSemeada("QUADRO_REMANEJAMENTO_LEI_12711_COM_AMPLA_CONCORRENCIA_E_PESSOA_COM_DEFICIENCIA", "v1");
        RegraDoCatalogoCitada momento = RegraSemeada("REMANEJAMENTO_NA_HORA", "v1");
        (string?[] ordem, LinhaDeclarada[] linhas) = RegrasDoPreenchimentoDeTeste.Itens(ocupacao.DeclaracaoDaRegra, quadro.DeclaracaoDaRegra);
        PreenchimentoDeclarado declarado = new(new(ocupacao), new(quadro), new(momento), ordem, linhas);
        FormaDoPreenchimento forma = PreenchimentoDasVagas.ConferirForma(declarado);
        forma.Recusas.Should().BeEmpty();
        ConferenciaDoPreenchimentoComAsRegras.Conferir(declarado, forma.Itens, false).Should().BeEmpty();
        PreenchimentoDeclarado versaoAnterior = declarado with { Ocupacao = new(RegraSemeada(ocupacao.Referencia.Codigo, "v1")) };
        FormaDoPreenchimento formaAnterior = PreenchimentoDasVagas.ConferirForma(versaoAnterior);
        formaAnterior.Recusas.Should().BeEmpty();
        ConferenciaDoPreenchimentoComAsRegras.Conferir(versaoAnterior, formaAnterior.Itens, false)
            .Select(recusa => recusa.Error.Code).Should().Equal(PreenchimentoDasVagasErrorCodes.OrdemDivergeDaRegra);
    }

    private static RegraDoCatalogoCitada RegraSemeada(string codigo, string versao) =>
        RegraDoCatalogoCitada.De(RegraCatalogoSeed.Itens.Single(regra => regra.Codigo == codigo && regra.Versao == versao).ParaRegraDoCatalogo());

    private static JsonElement Declaracao(string codigo, string versao = RegraCatalogoSeed.VersaoV1)
    {
        RegraCatalogoSeedItem item = RegraCatalogoSeed.Itens.Single(regra => regra.Codigo == codigo && regra.Versao == versao);
        using JsonDocument documento = JsonDocument.Parse(item.DeclaracaoDaRegraJson);
        return documento.RootElement.Clone();
    }
}
