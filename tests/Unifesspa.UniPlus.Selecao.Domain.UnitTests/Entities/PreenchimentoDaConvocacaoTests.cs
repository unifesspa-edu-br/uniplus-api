namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static InscricaoDeTeste;

public sealed class PreenchimentoDaConvocacaoTests
{
    private const string Habilitacao = "HABILITACAO";
    private const string Familia = "COMPOSICAO_FAMILIAR";
    private const string Parentesco = "PARENTESCO_MEMBRO_FAMILIA";
    private const string RendaMensal = "RENDA_MENSAL";

    private static readonly DateTimeOffset Inicio = new(2026, 2, 2, 12, 0, 0, TimeSpan.Zero);
    private static readonly JanelaDeTempo Prazo = new(Inicio, Inicio.AddDays(8));
    private static readonly MomentoDoPreenchimento NoPrazo = new(Prazo, Inicio.AddDays(1), TimeZoneInfo.Utc);
    private static readonly MomentoDoPreenchimento DepoisDoPrazo = NoPrazo with { Agora = Inicio.AddDays(9) };

    [Fact(DisplayName = "A resposta ausente fica como estava, a nula é retirada e a enviada substitui")]
    public void SalvarRascunho_RespostaAusenteNulaEEnviada_AplicaCadaUma()
    {
        PreenchimentoDaConvocacao preenchimento = Abrir(Guardado(Respostas(("TELEFONE", "94999990000"), ("NOME_SOCIAL", "Ariel Drumond"))));
        Dictionary<string, JsonElement> recebidas = Respostas(("SEXO_CIVIL", "FEMININO"));
        recebidas["NOME_SOCIAL"] = JsonSerializer.SerializeToElement<string?>(null);

        preenchimento.SalvarRascunho(Recebido(recebidas), Admitidas, NoPrazo).IsSuccess.Should().BeTrue();

        preenchimento.Conteudo.Preenchimento.Respostas.ToDictionary(static r => r.Key, static r => r.Value.GetString())
            .Should().BeEquivalentTo(new Dictionary<string, string?> { ["TELEFONE"] = "94999990000", ["SEXO_CIVIL"] = "FEMININO" });
    }

    [Fact(DisplayName = "O grupo enviado substitui a lista de pessoas, e o que não foi enviado fica como estava")]
    public void SalvarRascunho_GrupoEnviado_SubstituiSoAListaDele()
    {
        PreenchimentoDaConvocacao preenchimento = Abrir(Guardado([],
            (Familia, [Pessoa("mae", Parentesco, "PAI_OU_MAE"), Pessoa("irmao", Parentesco, "IRMAO")]),
            ("FONTES_DE_RENDA", [Pessoa("fonte", RendaMensal, "1000")])));

        preenchimento.SalvarRascunho(Recebido([], (Familia, [Pessoa("filho", Parentesco, "FILHO")])), Admitidas, NoPrazo)
            .IsSuccess.Should().BeTrue();

        IReadOnlyDictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>> grupos = preenchimento.Conteudo.Preenchimento.Grupos;
        grupos[Familia].Select(static p => p.Id).Should().Equal("filho");
        grupos["FONTES_DE_RENDA"].Select(static p => p.Id).Should().Equal("fonte");
    }

    [Fact(DisplayName = "O que a versão da chamada não pergunta não entra no que se grava")]
    public void Abrir_DadoQueAVersaoNaoPergunta_FicaDeFora()
    {
        PreenchimentoDaConvocacao preenchimento = Abrir(Guardado(
            Respostas(("TELEFONE", "94999990000"), ("PERGUNTA_RETIRADA", "resposta")), ("GRUPO_RETIRADO", [Pessoa("mae", Parentesco, "PAI_OU_MAE")])));

        preenchimento.Conteudo.Preenchimento.Respostas.Keys.Should().Equal("TELEFONE");
        preenchimento.Conteudo.Preenchimento.Grupos.Should().BeEmpty();
    }

    [Fact(DisplayName = "Prazo encerrado, formulário já enviado e resposta não admitida saem na mesma recusa, e nada muda")]
    public void SalvarRascunho_TresCausas_SomaAsRecusasSemAlterar()
    {
        PreenchimentoDaConvocacao preenchimento = Abrir(Guardado(Respostas(("TELEFONE", "94999990000"))), Situacao(Habilitacao, SituacaoDoPreenchimento.Enviado));

        Result salvo = preenchimento.SalvarRascunho(Recebido(Respostas(("PERGUNTA_DESCONHECIDA", "x"))), Admitidas, DepoisDoPrazo);

        salvo.Errors.Select(static e => e.Error.Code).Should().Equal(
            FormularioProcessoErrorCodes.EnvioForaDoPrazo, PreenchimentoDaConvocacaoErrorCodes.RascunhoSoAntesDoEnvio, InscricaoErrorCodes.DadoForaDoFormulario);
        preenchimento.Conteudo.Preenchimento.Respostas.Should().ContainSingle().Which.Value.GetString().Should().Be("94999990000");
    }

    [Theory(DisplayName = "Só o envio do próprio formulário, em qualquer convocação, encerra o rascunho dele")]
    [InlineData(Habilitacao, SituacaoDoPreenchimento.Enviado, false)]
    [InlineData(Habilitacao, SituacaoDoPreenchimento.Rascunho, true)]
    [InlineData("OUTRO_FORMULARIO", SituacaoDoPreenchimento.Enviado, true)]
    public void SalvarRascunho_SituacaoEmOutraConvocacao_DecideSeAceita(string formulario, SituacaoDoPreenchimento situacao, bool aceito) =>
        Abrir(Guardado([]), Situacao(formulario, situacao)).SalvarRascunho(Recebido([]), Admitidas, NoPrazo).IsSuccess.Should().Be(aceito);

    [Fact(DisplayName = "O rascunho não cobra as respostas obrigatórias")]
    public void SalvarRascunho_SemRespostas_Aceita() =>
        Abrir(Guardado([])).SalvarRascunho(Recebido([]), Admitidas, NoPrazo).IsSuccess.Should().BeTrue();

    private static PreenchimentoDaConvocacao Abrir(PreenchimentoDoCandidato guardado, params SituacaoDoPreenchimentoDaConvocacao[] situacoes) =>
        PreenchimentoDaConvocacao.Abrir(NovaInscricao(),
            new(Guid.CreateVersion7(), Guid.CreateVersion7(), "fase_habilitacao", new("LB_EP", "Baixa renda e escola pública")),
            Habilitacao, guardado, situacoes, Admitidas);

    private static SituacaoDoPreenchimentoDaConvocacao Situacao(string formulario, SituacaoDoPreenchimento situacao) =>
        new(Guid.CreateVersion7(), formulario, situacao, null);

    private static PreenchimentoDoCandidato Guardado(
        Dictionary<string, JsonElement> respostas, params (string Grupo, OcorrenciaDeGrupoInscricao[] Pessoas)[] grupos) =>
        PreenchimentoDoCandidato.Criar(OpcoesDeCursoDaInscricao.Reidratar(null, null), respostas, Grupos(grupos), SemAceites());

    private static PreenchimentoDoCandidato Recebido(
        Dictionary<string, JsonElement> respostas, params (string Grupo, OcorrenciaDeGrupoInscricao[] Pessoas)[] grupos) =>
        PreenchimentoDoCandidato.ParaValidacao(OpcoesDeCursoDaInscricao.Reidratar(null, null), respostas, Grupos(grupos), SemAceites());

    private static Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>> Grupos((string Grupo, OcorrenciaDeGrupoInscricao[] Pessoas)[] grupos) =>
        grupos.ToDictionary(static g => g.Grupo, static g => (IReadOnlyList<OcorrenciaDeGrupoInscricao>)g.Pessoas, StringComparer.Ordinal);

    private static OcorrenciaDeGrupoInscricao Pessoa(string id, string dado, string valor) => new(id, Respostas((dado, valor)));
}
