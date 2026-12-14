namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities.InscricaoDeTeste;

public sealed class InscricaoCorrecaoPendenteTests
{
    [Fact]
    public void Submeter_TrocaDeCursoNaCorrecaoSemListaDeEspera_Recusa()
    {
        Inscricao inscricao = InscricaoEnviadaComFormularios();
        RespostasAdmitidas admitidas = AdmitidasPara(inscricao) with { OfertasDeCurso = AdmitidasComDuasOpcoes.OfertasDeCurso, OpcoesDeCurso = new(1, true) };
        PreenchimentoDoCandidato pedido = PreenchimentoDoCandidato.Criar(
            OpcoesDeCursoDaInscricao.Reidratar(SegundaOfertaDoProcesso, null), Respostas(), SemGrupos(), SemAceites());
        Inscricao copia = inscricao;
        ApuracaoDoEnvio apuracao = Apuracao(FormularioDeTeste.AvaliacaoSemOcultos);
        copia.RecusasDoEnvio(pedido, admitidas, apuracao).Should().Contain(e => e.Error.Code == InscricaoErrorCodes.ListaDeEsperaObrigatoria);
        Result<ComprovanteInscricao> resultado = copia.Submeter("000123", pedido, admitidas, apuracao, PrecondicaoIfMatch.DeTags([copia.ETag]), Instante());
        resultado.Errors.Should().Contain(e => e.Error.Code == InscricaoErrorCodes.ListaDeEsperaObrigatoria);
    }

    [Fact]
    public void Submeter_CorrecaoPendenteComIndicacao_EmiteNovoComprovante()
    {
        Inscricao inscricao = InscricaoEnviadaComFormularios();
        RespostasAdmitidas admitidas = AdmitidasPara(inscricao) with { OpcoesDeCurso = new(1, true) };
        PreenchimentoDoCandidato pedido = PreenchimentoDoCandidato.Criar(
            OpcoesDeCursoDaInscricao.Reidratar(OfertaDoProcesso, null, OfertaDoProcesso), Respostas(), SemGrupos(), SemAceites());
        Inscricao visao = inscricao;
        Result<ComprovanteInscricao> resultado = visao.Submeter("000123", pedido, admitidas,
            Apuracao(FormularioDeTeste.AvaliacaoSemOcultos), PrecondicaoIfMatch.DeTags([visao.ETag]), Instante());
        resultado.IsSuccess.Should().BeTrue();
        resultado.Value!.OfertaCursoListaDeEsperaId.Should().Be(OfertaDoProcesso);
        resultado.Value.IntegridadeConfere().Should().BeTrue();
    }

    private static Inscricao InscricaoEnviadaComFormularios()
    {
        Inscricao inscricao = NovaInscricaoEnviada();
        FormularioDaInscricao formulario = inscricao.Formulario;
        FormulariosDasRespostas formularios = new(new Dictionary<string, string>
        {
            ["CPF"] = "PRIMEIRO",
            ["RG_NUMERO"] = "PRIMEIRO",
            ["TELEFONE"] = "SEGUNDO",
        }, [], new Dictionary<string, string> { ["PRIMEIRO"] = "INSCRICAO", ["SEGUNDO"] = "INSCRICAO" });
        FormularioDaInscricao enviado = FormularioDaInscricao.Reidratar(formulario.VersaoFormularioId, formulario.Preenchimento,
            formulario.Derivados, formulario.DefinicoesDasRespostas, formularios);
        return Inscricao.Reidratar(inscricao.Id, inscricao.ProcessoSeletivoId, inscricao.Titular, inscricao.Estado, enviado,
            inscricao.Revisao, new DatasDeGravacaoDaInscricao(inscricao.CreatedAt, inscricao.UpdatedAt));
    }

    private static RespostasAdmitidas AdmitidasPara(Inscricao inscricao) =>
        Admitidas with { Formularios = inscricao.Formulario.FormulariosDasRespostas };

}
