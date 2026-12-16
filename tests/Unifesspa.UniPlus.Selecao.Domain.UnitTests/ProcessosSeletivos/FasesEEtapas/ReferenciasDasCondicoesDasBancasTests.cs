namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.FasesEEtapas;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Referencias;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.FasesEEtapas.CenarioDeProcesso;

public sealed class ReferenciasDasCondicoesDasBancasTests
{
    private static readonly ChaveLocal Chave = ChaveLocal.Criar("banca").Value;

    [Fact]
    public void CondicaoDoPublicoDaEtapa_ReferenciaDadoEValor()
    {
        EtapaProcesso etapa = EtapaNaFase("INSCRICAO").Adotada();
        CondicaoDnf condicao = CondicaoDnf.Criar("MODALIDADE", Operador.AlgumDe, JsonSerializer.SerializeToElement(new[] { "AC", "PCD" })).Value!;
        etapa.DefinirCondicaoDoPublico(PredicadoDnf.CriarDeCondicoesAgrupadas([(1, condicao)]).Value!);
        FaseCronograma fase = new ModeloDeFase("INSCRICAO", 1).Adotada();
        ConfiguracaoDeclarada configuracao = DeclaracoesAdotadasDeTeste.Lida([fase], [etapa], OrigemNoDocumento.Identidade);

        ReferenciasVivas.DadosCitados(configuracao).Should().Contain("MODALIDADE");
        ReferenciasVivas.Vinculos(configuracao).Valores.Should().Contain(("MODALIDADE", "PCD"));
        ReferenciasVivas.PrimeiroValorRemovido(configuracao, "MODALIDADE", new HashSet<string> { "AC" }).Should().Be("PCD");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CondicaoDaBanca_ValorRemovido_EEncontrado(bool etapa)
    {
        ConfiguracaoDeclarada configuracao = Configuracao(etapa, ItemComCondicao());
        ReferenciasVivas.PrimeiroValorRemovido(configuracao, "DADO_BANCA", new HashSet<string> { "AC" }).Should().Be("PCD");
        ReferenciasVivas.DadosCitados(configuracao).Should().Contain("DADO_BANCA");
        ReferenciasVivas.CondicoesVivasComOperador(configuracao).Should().ContainSingle(c => c.Dado == "DADO_BANCA" && c.Operador == Operador.AlgumDe);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ItemSemCondicao_NaoAcrescentaReferencias(bool etapa)
    {
        ConfiguracaoDeclarada configuracao = Configuracao(etapa, ItemDeConferencia.Criar(Chave, "Verificar", 1));
        ConfiguracaoDeclarada semItem = Configuracao(etapa);
        ReferenciasVivas.CondicoesVivas(configuracao).Select(c => (c.Dado, c.Valor.GetRawText()))
            .Should().Equal(ReferenciasVivas.CondicoesVivas(semItem).Select(c => (c.Dado, c.Valor.GetRawText())));
        ReferenciasVivas.DadosCitados(configuracao).Should().Equal(ReferenciasVivas.DadosCitados(semItem));
        ReferenciasVivas.PrimeiroValorRemovido(configuracao, "DADO_BANCA", []).Should().BeNull();
    }

    private static ItemDeConferencia ItemComCondicao()
    {
        CondicaoDnf condicao = CondicaoDnf.Criar("DADO_BANCA", Operador.AlgumDe, JsonSerializer.SerializeToElement(new[] { "AC", "PCD" })).Value!;
        PredicadoDnf predicado = PredicadoDnf.CriarDeCondicoesAgrupadas([(1, condicao)]).Value!;
        return ItemDeConferencia.Criar(Chave, "Verificar", 1, predicado);
    }

    private static ConfiguracaoDeclarada Configuracao(bool etapa, params ItemDeConferencia[] itens)
    {
        BancaRequerida faseBanca = BancaRequerida.Criar(Chave, TiposDeBancaCopiadosDeTeste.De(TipoDeBanca.AnaliseDocumental), []);
        BancaDaEtapa etapaBanca = BancaDaEtapa.Criar(Chave, TiposDeBancaCopiadosDeTeste.De(TipoDeBanca.AnaliseDocumental));
        FaseCronograma fase = (new ModeloDeFase("INSCRICAO", 1) { Bancas = etapa ? [] : [faseBanca] }).Adotada();
        EtapaProcesso[] etapas = etapa ? [(EtapaNaFase("INSCRICAO") with { Bancas = [etapaBanca] }).Adotada()] : [];
        ConfiguracaoDeclarada configuracao = DeclaracoesAdotadasDeTeste.Lida([fase], etapas, OrigemNoDocumento.Identidade);
        ConferenciasDasBancasPorChave conferencias = new([new(Chave, null, itens)]);
        return configuracao.ComConferenciasDasBancas(etapa ? null : conferencias, etapa ? conferencias : null);
    }
}
