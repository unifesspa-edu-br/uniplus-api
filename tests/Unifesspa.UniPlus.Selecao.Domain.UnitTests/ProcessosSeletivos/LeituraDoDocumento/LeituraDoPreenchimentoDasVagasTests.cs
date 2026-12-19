namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Vagas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using Xunit;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities.ApoioDoPreenchimentoDasVagas;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento.VagasDoDocumentoDeTeste;

public sealed class LeituraDoPreenchimentoDasVagasTests
{
    [Fact]
    public void Ler_SemBloco_NaoDeclaraNemRecusa()
    {
        PreenchimentoLido lido = LeituraDoPreenchimentoDasVagas.Ler(new(null, []), new([], []), Cadastros());

        lido.Preenchimento.Should().BeNull();
        lido.Recusadas.Should().BeEmpty();
    }

    [Fact]
    public void Ler_RegraNaoEncontrada_ApontaOCampoDoDocumento()
    {
        VagasNoDocumento vagas = new(null, []) { Preenchimento = new(new("INEXISTENTE", "v1"), [], null, [], null) };

        PreenchimentoLido lido = LeituraDoPreenchimentoDasVagas.Ler(vagas, new([], []), Cadastros());

        Causas(lido.Recusadas).Should().Contain(causa => causa.Ponteiro == "/preenchimentoDasVagas/regraDeOcupacao");
    }
    private static ReferenciaDeRegraNoDocumento Referencia(TipoRegra tipo, int indice)
    {
        RegraCatalogo regra = RegrasDoPreenchimentoDeTeste.RegraDaSemente(tipo, indice);
        return new(regra.Codigo, regra.Versao);
    }

    private static CadastrosCitadosNoDocumento CadastrosComRegras()
    {
        CadastrosCitadosNoDocumento originais = Cadastros();
        RegraCatalogo ocupacao = RegrasDoPreenchimentoDeTeste.RegraDaSemente(TipoRegra.RegraOcupacaoVagas, 4);
        RegraCatalogo quadro = RegrasDoPreenchimentoDeTeste.RegraDaSemente(TipoRegra.RegraQuadroRemanejamento, 4);
        Dictionary<(string Codigo, string Versao), RegraDoCatalogoCitada> regras = new(originais.Catalogo.Regras)
        {
            [(ocupacao.Codigo, ocupacao.Versao)] = RegraDoCatalogoCitada.De(ocupacao),
            [(quadro.Codigo, quadro.Versao)] = RegraDoCatalogoCitada.De(quadro),
        };
        AcrescentarRegras(regras);
        return new(originais.LidoEm) { Catalogo = new() { Regras = regras }, VagasEExigencias = originais.VagasEExigencias };
    }

    private static void AcrescentarRegras(Dictionary<(string Codigo, string Versao), RegraDoCatalogoCitada> regras)
    {
        foreach (TipoRegra tipo in new[] { TipoRegra.RegraOcupacaoVagas, TipoRegra.RegraQuadroRemanejamento })
        {
            RegraCatalogo fechada = RegrasDoPreenchimentoDeTeste.RegraDaSemente(tipo, 2);
            regras[(fechada.Codigo, fechada.Versao)] = RegraDoCatalogoCitada.De(fechada);
        }
        RegraCatalogo momento = RegraCatalogo.Criar("MOMENTO", "v1", TipoRegra.RegraMomentoRemanejamento,
            JsonSerializer.Deserialize<JsonElement>("{}"), JsonSerializer.Deserialize<JsonElement>("[]"), "Base legal");
        regras[(momento.Codigo, momento.Versao)] = RegraDoCatalogoCitada.De(momento);
    }

    [Fact]
    public void Ler_RegraDeOcupacaoNaoCitada_RecusaApenasObrigatoriedade()
    {
        CadastrosCitadosNoDocumento cadastros = CadastrosComRegras();
        ReferenciaDeRegraNoDocumento quadro = Referencia(TipoRegra.RegraQuadroRemanejamento, 4);
        VagasNoDocumento vagas = new(null, []) { Preenchimento = new(null, ["AC", "PCD"], quadro, [new("AC", null), new("PCD", ["AC"])], null) };
        DistribuicoesLidas distribuicoes = new([new(Oferta(), 0, [], [])], []);

        PreenchimentoLido lido = LeituraDoPreenchimentoDasVagas.Ler(vagas, distribuicoes, cadastros);

        Causas(lido.Recusadas).Should().Equal(("/preenchimentoDasVagas/regraDeOcupacao", PreenchimentoDasVagasErrorCodes.RegraDeOcupacaoObrigatoria));
    }
    [Fact]
    public void Ler_CodigoInvalido_PreservaConferenciasIndependentes()
    {
        CadastrosCitadosNoDocumento cadastros = CadastrosComRegras();
        ReferenciaDeRegraNoDocumento quadro = Referencia(TipoRegra.RegraQuadroRemanejamento, 4);
        VagasNoDocumento vagas = new(null, []) { Preenchimento = new(new("INEXISTENTE", "v1"), ["!", "AC"], quadro, [new("AC", null)], null) };

        PreenchimentoLido lido = LeituraDoPreenchimentoDasVagas.Ler(vagas, new([], []), cadastros);

        Causas(lido.Recusadas).Select(causa => causa.Codigo).Should().ContainInOrder(
            PreenchimentoDasVagasErrorCodes.CodigoDeModalidadeInvalido, PreenchimentoDasVagasErrorCodes.RegraNaoEncontrada,
            PreenchimentoDasVagasErrorCodes.RegraDeConjuntoAbertoSemOfertaAberta);
    }

    [Fact]
    public void Ler_OfertaRecusada_NaoConfereModalidadesContraOfertas()
    {
        CadastrosCitadosNoDocumento cadastros = CadastrosComRegras();
        ReferenciaDeRegraNoDocumento ocupacao = Referencia(TipoRegra.RegraOcupacaoVagas, 4);
        ReferenciaDeRegraNoDocumento quadro = Referencia(TipoRegra.RegraQuadroRemanejamento, 4);
        VagasNoDocumento vagas = new(null, [Distribuicao(0, "INEXISTENTE")]) { Preenchimento = new(ocupacao, ["AC", "PCD"], quadro, [new("AC", null), new("PCD", ["AC"])], null) };
        DistribuicoesLidas distribuicoes = LeituraDasDistribuicoesDeVagas.Ler(vagas.Distribuicoes, cadastros);

        distribuicoes.Recusadas.Should().NotBeEmpty();
        LeituraDoPreenchimentoDasVagas.Ler(vagas, distribuicoes, cadastros).Recusadas.Should().BeEmpty();
    }
    private static VagasNoDocumento VagasComPreenchimento(string?[] ordem) => new(1, [Distribuicao(0)])
    {
        Preenchimento = new(Referencia(TipoRegra.RegraOcupacaoVagas, 2), ordem,
            Referencia(TipoRegra.RegraQuadroRemanejamento, 2), [new("AC", null), new("AC_PCD", ["AC"])], new("MOMENTO", "v1")),
    };

    [Fact]
    public void Ler_PreenchimentoValidoEOrdemAntiga_LePreenchimentoERecusaOrdem()
    {
        VagasNoDocumento vagas = VagasComPreenchimento(["AC", "AC_PCD"]) with { Cascata = Cascata(DestinosConformes()) };
        VagasLidas lidas = VagasLidas.Ler(Declaracoes(vagas), CadastrosComRegras());

        lidas.Vagas.Preenchimento.Should().NotBeNull();
        lidas.Vagas.Preenchimento!.OrdemDeOcupacao.Select(item => item.ModalidadeCodigo).Should().Equal("AC", "AC_PCD");
        Causas(lidas.Origem.PartesRecusadas).Should().Equal(("/ordemDeRemanejamento", PreenchimentoDasVagasErrorCodes.OrdemDeRemanejamentoAntigaNaoAceita));
    }

    [Fact]
    public void Ler_BlocosValidos_DeclaraPreenchimentoCompleto()
    {
        VagasLidas lidas = VagasLidas.Ler(Declaracoes(VagasComPreenchimento(["AC", "AC_PCD"])), CadastrosComRegras());
        PreenchimentoDasVagas preenchimento = lidas.Vagas.Preenchimento!;

        preenchimento.Should().NotBeNull();
        preenchimento.OrdemDeOcupacao.Select(item => item.ModalidadeCodigo).Should().Equal("AC", "AC_PCD");
        preenchimento.Linhas.Select(item => item.ModalidadeCodigo).Should().Equal("AC", "AC_PCD");
        preenchimento.Linhas[0].Destinos.Should().BeEmpty();
        preenchimento.Linhas[1].Destinos.Select(item => item.ModalidadeCodigo).Should().Equal("AC");
        preenchimento.RegraDeOcupacao.Codigo.Should().Be(Referencia(TipoRegra.RegraOcupacaoVagas, 2).Codigo);
        preenchimento.RegraDoQuadro.Codigo.Should().Be(Referencia(TipoRegra.RegraQuadroRemanejamento, 2).Codigo);
        preenchimento.RegraDoMomento!.Codigo.Should().Be("MOMENTO");
    }

    [Fact]
    public void ComOfertas_OfertaValida_MantemResultadoDoRascunho()
    {
        VagasNoDocumento vagas = VagasComPreenchimento(["AC", "AC_PCD"]);
        CadastrosCitadosNoDocumento cadastros = CadastrosComRegras();
        DistribuicoesLidas distribuicoes = LeituraDasDistribuicoesDeVagas.Ler(vagas.Distribuicoes, cadastros);
        PreenchimentoLido rascunho = LeituraDoPreenchimentoDasVagas.Ler(vagas, distribuicoes, cadastros);
        PreenchimentoLido retificacao = LeituraDoPreenchimentoDasVagas.ComOfertas(vagas, [.. distribuicoes.Adotadas.Select(d => d.Distribuicao!)], cadastros);

        retificacao.Preenchimento.Should().BeEquivalentTo(rascunho.Preenchimento, opcoes => opcoes.Excluding(membro => membro.Name.EndsWith("Id", StringComparison.Ordinal)));
        retificacao.Recusadas.Should().BeEquivalentTo(rascunho.Recusadas);
        retificacao.Preenchimento.Should().NotBeNull();
    }

    [Fact]
    public void ComOfertas_SemOferta_RecusaModalidadesNaoOfertadas()
    {
        VagasNoDocumento vagas = VagasComPreenchimento(["AC", "AC_PCD"]);
        PreenchimentoLido lido = LeituraDoPreenchimentoDasVagas.ComOfertas(vagas, [], CadastrosComRegras());

        lido.Preenchimento.Should().BeNull();
        Causas(lido.Recusadas).Should().Contain(causa => causa.Codigo == PreenchimentoDasVagasErrorCodes.ModalidadeNaoOfertada);
    }

    [Fact]
    public void Ler_OrdemDivergente_ApontaOrdemDeOcupacao()
    {
        VagasNoDocumento vagas = VagasComPreenchimento(["AC_PCD", "AC"]);
        CadastrosCitadosNoDocumento cadastros = CadastrosComRegras();
        DistribuicoesLidas distribuicoes = LeituraDasDistribuicoesDeVagas.Ler(vagas.Distribuicoes, cadastros);

        PreenchimentoLido lido = LeituraDoPreenchimentoDasVagas.Ler(vagas, distribuicoes, cadastros);

        Causas(lido.Recusadas).Should().Contain(("/preenchimentoDasVagas/ordemDeOcupacao", PreenchimentoDasVagasErrorCodes.OrdemDivergeDaRegra));
    }
    [Fact]
    public void Ler_VariasConferencias_PreservaSequenciaDePonteirosECodigos()
    {
        CadastrosCitadosNoDocumento cadastros = CadastrosComRegras();
        VagasNoDocumento vagas = new(null, []) { Preenchimento = new(new("INEXISTENTE", "v1"), ["!", "AC"], Referencia(TipoRegra.RegraQuadroRemanejamento, 4), [new("AC", null)], new("AUSENTE", "v1")) };

        PreenchimentoLido lido = LeituraDoPreenchimentoDasVagas.Ler(vagas, new([], []), cadastros);

        Causas(lido.Recusadas).Should().Equal(
            ("/preenchimentoDasVagas/ordemDeOcupacao/0", PreenchimentoDasVagasErrorCodes.CodigoDeModalidadeInvalido),
            ("/preenchimentoDasVagas/regraDeOcupacao", PreenchimentoDasVagasErrorCodes.RegraNaoEncontrada),
            ("/preenchimentoDasVagas/regraDoMomentoDoRemanejamento", PreenchimentoDasVagasErrorCodes.RegraNaoEncontrada),
            ("/preenchimentoDasVagas/regraDoQuadroDeRemanejamento", PreenchimentoDasVagasErrorCodes.RegraDeConjuntoAbertoSemOfertaAberta),
            ("/preenchimentoDasVagas/ordemDeOcupacao/1", PreenchimentoDasVagasErrorCodes.ModalidadeNaoOfertada),
            ("/preenchimentoDasVagas/quadroDeRemanejamento/0/modalidadeCodigo", PreenchimentoDasVagasErrorCodes.ModalidadeNaoOfertada));
    }
}
