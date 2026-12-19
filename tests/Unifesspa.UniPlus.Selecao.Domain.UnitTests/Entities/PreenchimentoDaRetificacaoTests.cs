namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento.VagasDoDocumentoDeTeste;

public sealed class PreenchimentoDaRetificacaoTests
{
    [Fact]
    public void Ler_SemBloco_NaoPlanejaPreenchimento()
    {
        DeclaracoesDoDocumento declaracoes = new(new(null, null, null, null, null, null, null), []);
        CadastrosCitadosNoDocumento cadastros = new(DateTimeOffset.UtcNow);
        PreenchimentoLido lido = PreenchimentoDaRetificacao.Ler(declaracoes, ApoioDaPublicacaoDoProcessoSeletivo.NovoProcessoConforme().Declaracao(), cadastros);
        lido.Preenchimento.Should().BeNull();
        lido.Origem().PartesRecusadas.Should().BeEmpty();
    }

    private static CadastrosCitadosNoDocumento CadastrosComRegras()
    {
        CadastrosCitadosNoDocumento originais = Cadastros();
        RegraCatalogo ocupacao = RegrasDoPreenchimentoDeTeste.RegraDaSemente(TipoRegra.RegraOcupacaoVagas, 2);
        RegraCatalogo quadro = RegrasDoPreenchimentoDeTeste.RegraDaSemente(TipoRegra.RegraQuadroRemanejamento, 2);
        RegraCatalogo momento = RegraCatalogo.Criar("MOMENTO", "v1", TipoRegra.RegraMomentoRemanejamento,
            JsonSerializer.Deserialize<JsonElement>("{}"), JsonSerializer.Deserialize<JsonElement>("[]"), "Base legal");
        Dictionary<(string Codigo, string Versao), RegraDoCatalogoCitada> regras = new(originais.Catalogo.Regras)
        {
            [(ocupacao.Codigo, ocupacao.Versao)] = RegraDoCatalogoCitada.De(ocupacao),
            [(quadro.Codigo, quadro.Versao)] = RegraDoCatalogoCitada.De(quadro),
            [(momento.Codigo, momento.Versao)] = RegraDoCatalogoCitada.De(momento),
        };
        return new(originais.LidoEm) { Catalogo = new() { Regras = regras }, VagasEExigencias = originais.VagasEExigencias };
    }

    private static VagasNoDocumento VagasComPreenchimento()
    {
        RegraCatalogo ocupacao = RegrasDoPreenchimentoDeTeste.RegraDaSemente(TipoRegra.RegraOcupacaoVagas, 2);
        RegraCatalogo quadro = RegrasDoPreenchimentoDeTeste.RegraDaSemente(TipoRegra.RegraQuadroRemanejamento, 2);
        return Vagas(Distribuicao(0)) with
        {
            Preenchimento = new(new(ocupacao.Codigo, ocupacao.Versao), ["AC", "AC_PCD"], new(quadro.Codigo, quadro.Versao),
                [new("AC", null), new("AC_PCD", ["AC"])], new("MOMENTO", "v1")),
        };
    }

    [Fact]
    public void Ler_PreenchimentoValidoEOrdemAntiga_RecusaOrdemAntiga()
    {
        CadastrosCitadosNoDocumento cadastros = CadastrosComRegras();
        VagasNoDocumento vagas = VagasComPreenchimento();
        ConfiguracaoDeclarada original = ApoioDaPublicacaoDoProcessoSeletivo.NovoProcessoConforme().Declaracao();
        ConfiguracaoDeclarada configuracao = new(original.Identidade, original.Cronograma, original.Avaliacao,
            VagasLidas.Ler(Declaracoes(vagas), cadastros).Vagas, original.Exigencias, original.Coleta, original.DivulgacaoETaxa);
        PreenchimentoLido semOrdem = PreenchimentoDaRetificacao.Ler(Declaracoes(vagas), configuracao, cadastros);
        PreenchimentoLido comOrdem = PreenchimentoDaRetificacao.Ler(Declaracoes(vagas with { Cascata = Cascata(DestinosConformes()) }), configuracao, cadastros);

        semOrdem.Preenchimento.Should().NotBeNull();
        semOrdem.Recusadas.Should().BeEmpty();
        comOrdem.Preenchimento.Should().NotBeNull();
        Causas(comOrdem.Recusadas).Should().Equal(("/ordemDeRemanejamento", PreenchimentoDasVagasErrorCodes.OrdemDeRemanejamentoAntigaNaoAceita));
    }

    [Fact]
    public void Ler_OrdemAntigaEPreenchimentoInvalido_RecusaOrdemAntesDoPreenchimento()
    {
        VagasNoDocumento vagas = new(null, []) { Cascata = Cascata(DestinosConformes()), Preenchimento = new(null, [], null, [], null) };
        PreenchimentoLido lido = PreenchimentoDaRetificacao.Ler(Declaracoes(vagas), ApoioDaPublicacaoDoProcessoSeletivo.NovoProcessoConforme().Declaracao(), Cadastros());

        Causas(lido.Recusadas).First().Should().Be(("/ordemDeRemanejamento", PreenchimentoDasVagasErrorCodes.OrdemDeRemanejamentoAntigaNaoAceita));
        Causas(lido.Recusadas).Should().Contain(causa => causa.Ponteiro!.StartsWith("/preenchimentoDasVagas", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("/preenchimentoDasVagas", true)]
    [InlineData("/preenchimentoDasVagas/quadroDeRemanejamento", true)]
    [InlineData("/vagas", false)]
    public void MudaOPreenchimento_ConformeBloco_IdentificaMudanca(string bloco, bool esperado)
    {
        AlteracoesDoDocumento alteracoes = new([new(bloco, null, null, bloco, TipoDaAlteracao.CampoAlterado)]);
        alteracoes.MudaOPreenchimento.Should().Be(esperado);
    }
}
