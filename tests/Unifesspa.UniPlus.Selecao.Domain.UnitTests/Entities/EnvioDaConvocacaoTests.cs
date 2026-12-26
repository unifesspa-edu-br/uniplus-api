namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static InscricaoDeTeste;

/// <summary>
/// O envio da habilitação de quem informou o nome e a família na inscrição, com um documento de renda por pessoa da família.
/// </summary>
public sealed class EnvioDaConvocacaoTests
{
    private const string Habilitacao = "HABILITACAO";
    private const string Profissao = "PROFISSAO";
    private const string Familia = "FAMILIA";
    private const string CpfDoFamiliar = "CPF_MEMBRO_FAMILIA";

    private static readonly Guid InscricaoId = Guid.Parse("01a12693-0000-7000-8000-0000000000e1");
    private static readonly Guid Exigencia = Guid.Parse("01a12693-0000-7000-8000-0000000000d1");
    private static readonly DateTimeOffset Inicio = new(2026, 2, 2, 12, 0, 0, TimeSpan.Zero);
    private static readonly MomentoDoPreenchimento NoPrazo = new(new(Inicio, Inicio.AddDays(8)), Inicio.AddDays(1), TimeZoneInfo.Utc);

    private static readonly ConvocacaoDoPreenchimento Convocacao = new(Guid.Parse("01a12693-0000-7000-8000-0000000000c1"),
        Guid.Parse("01a12693-0000-7000-8000-0000000000f1"), "fase_habilitacao", new("LB_EP", "Baixa renda e escola pública"));

    private static readonly RespostasAdmitidas DaHabilitacao = Admitidas with
    {
        Definicoes = new Dictionary<string, DefinicaoDaResposta>(StringComparer.Ordinal) { [Profissao] = Texto() },
        DoNivelSuperior = new HashSet<string>(StringComparer.Ordinal) { Profissao },
        SubitensPorGrupo = new Dictionary<string, IReadOnlySet<string>>(StringComparer.Ordinal),
        Termos = new Dictionary<TermoNoFormulario, TermoAdmitido>(),
    };

    [Fact(DisplayName = "O envio guarda as respostas, marca o instante e emite o comprovante da convocação")]
    public void Enviar_PrimeiroEnvio_GuardaEEmite()
    {
        PreenchimentoDaConvocacao preenchimento = Abrir();

        ComprovanteInscricao comprovante = Enviar(preenchimento);

        preenchimento.EnviadoEm.Should().Be(NoPrazo.Agora);
        preenchimento.Conteudo.Preenchimento.Respostas[Profissao].GetString().Should().Be("Pescadora");
        (comprovante.InscricaoId, comprovante.NumeroInscricao, comprovante.Instante).Should().Be((InscricaoId, "00000001", NoPrazo.Agora));
        (comprovante.ConvocacaoId, comprovante.FormularioCodigo, comprovante.VersaoConfiguracaoId, comprovante.ModalidadeCodigo)
            .Should().Be(((Guid?)Convocacao.Id, Habilitacao, (Guid?)Convocacao.VersaoConfiguracaoId, "LB_EP"));
        comprovante.IntegridadeConfere().Should().BeTrue();
    }

    [Fact(DisplayName = "O formulário já enviado se envia de novo no prazo")]
    public void Enviar_JaEnviado_Aceita() => Enviar(Abrir(new SituacaoDoPreenchimentoDaConvocacao(
        Convocacao.Id, Habilitacao, SituacaoDoPreenchimento.Enviado, Inicio))).Should().NotBeNull();

    [Fact(DisplayName = "O formulário que só outra convocação enviou não se envia por esta, com o prazo aberto ou encerrado")]
    public void Enviar_EnviadoEmOutraConvocacao_Recusa()
    {
        PreenchimentoDaConvocacao preenchimento = Abrir(new SituacaoDoPreenchimentoDaConvocacao(
            Guid.CreateVersion7(), Habilitacao, SituacaoDoPreenchimento.Enviado, Inicio));
        ApuracaoDoEnvio apuracao = new(Avaliacao(SituacaoDoDocumento.Satisfeita), SemDerivados(), DefinicoesDosDerivados, []);

        FieldError recusa = preenchimento.Enviar(Recebido(), DaHabilitacao, apuracao, NoPrazo).Errors.Should().ContainSingle().Subject;

        recusa.Error.Code.Should().Be(PreenchimentoDaConvocacaoErrorCodes.EnviadoEmOutraConvocacao);
        recusa.Error.Message.Should().Be("Este formulário foi enviado em outra convocação sua. Nesta convocação, não é possível enviá-lo de novo.");
        preenchimento.RecusasDoMomentoDoEnvio(NoPrazo with { Agora = Inicio.AddDays(9) }).Select(static e => e.Error.Code).Should().Equal(
            FormularioProcessoErrorCodes.EnvioForaDoPrazo, PreenchimentoDaConvocacaoErrorCodes.EnviadoEmOutraConvocacao);
        preenchimento.EnviadoEm.Should().BeNull();
    }

    [Fact(DisplayName = "O comprovante leva o nome da inscrição, e o nome cifrado sai só entre as respostas sensíveis")]
    public void Enviar_NomeCifrado_SaiSoNasSensiveis()
    {
        ComprovanteInscricao comprovante = Enviar(Abrir());

        comprovante.RespostasSensiveis.Should().ContainKey("NOME").WhoseValue.GetString().Should().Be("Fernanda Drumond");
        comprovante.Respostas.Keys.Should().BeEquivalentTo("DESEJA_NOME_SOCIAL", "NOME_SOCIAL", Profissao);
    }

    [Fact(DisplayName = "O nome social de quem não optou por ele não vai ao comprovante")]
    public void Enviar_SemOpcaoPeloNomeSocial_NaoOCopia() =>
        Enviar(Abrir(desejaNomeSocial: false)).Respostas.Should().NotContainKey("NOME_SOCIAL");

    [Fact(DisplayName = "As opções de curso, que são da inscrição, não vão ao comprovante nem ao formulário da convocação")]
    public void Enviar_OpcoesDeCurso_FicamDeFora()
    {
        PreenchimentoDaConvocacao preenchimento = Abrir();

        ComprovanteInscricao comprovante = Enviar(preenchimento);

        (comprovante.OfertaCursoId, comprovante.OfertaCursoSegundaOpcaoId).Should().Be(((Guid?)null, (Guid?)null));
        preenchimento.Conteudo.Preenchimento.Opcoes.Primeira.Should().BeNull();
    }

    [Fact(DisplayName = "Do grupo de outro formulário o comprovante leva todas as pessoas, na ordem, e o parentesco só de quem envia")]
    public void Enviar_DocumentoPorPessoaDaInscricao_CopiaSoAIdentidade()
    {
        IReadOnlyList<OcorrenciaDeGrupoInscricao> pessoas = Enviar(Abrir()).Grupos.Should().ContainKey(Familia).WhoseValue;

        pessoas.Select(static p => p.Id).Should().Equal("eu", "mae", "irmao");
        pessoas[0].Respostas.Keys.Should().Equal(CandidatoComoMembro.DadoParentesco);
        pessoas.Skip(1).Should().OnlyContain(static p => p.Respostas.Count == 0);
    }

    [Fact(DisplayName = "O grupo que nenhum documento cita não vai ao comprovante")]
    public void Enviar_SemDocumentoPorPessoa_NaoCopiaOGrupo()
    {
        ApuracaoDoEnvio semDocumento = new(Avaliacao(SituacaoDoDocumento.NaoExigido), SemDerivados(), DefinicoesDosDerivados, []);

        Abrir().Enviar(Recebido(), DaHabilitacao, semDocumento, NoPrazo).Value!.Grupos.Should().BeEmpty();
    }

    [Fact(DisplayName = "O comprovante com documento por pessoa, grupo de outro formulário e nome cifrado tem o hash fixo")]
    public void Enviar_ComDocumentoGrupoENomeCifrado_TemOHashFixo() =>
        Enviar(Abrir()).HashIntegridade.Should().Be("d527f772ff06a79afe169f6f150412c3c17c93b35014f6f4f03bf0449aac447d");

    [Fact(DisplayName = "O CPF de cada familiar informado no formulário da convocação vai à área cifrada, e o da própria pessoa não é guardado")]
    public void Enviar_FamiliaComCpf_GuardaCifradoOCpfDeCadaFamiliar()
    {
        RespostasAdmitidas comFamilia = DaHabilitacaoComFamilia();
        PreenchimentoDaConvocacao preenchimento = PreenchimentoDaConvocacao.Abrir(Convocada(true), Convocacao, Habilitacao,
            PreenchimentoDoCandidato.Criar(OpcoesDeCursoDaInscricao.Reidratar(OfertaDoProcesso, null), Respostas([]), SemGrupos(), SemAceites()),
            [], comFamilia);
        ApuracaoDoEnvio apuracao = new(Avaliacao(SituacaoDoDocumento.NaoExigido), SemDerivados(), DefinicoesDosDerivados, []);

        ComprovanteInscricao comprovante = preenchimento.Enviar(FamiliaComCpfs(), comFamilia, apuracao, NoPrazo).Value!;

        comprovante.NumerosDeDocumentoDasOcorrencias().Select(static n => (n.Key.OcorrenciaId, n.Value.GetString())).Should().BeEquivalentTo(
            [("mae", PersonasDeTeste.KevinCarvalho.Valor), ("irmao", PersonasDeTeste.ErickIsaacRamos.Valor)]);
        comprovante.Grupos[Familia].Should().OnlyContain(static p => !p.Respostas.ContainsKey(CpfDoFamiliar));
        comprovante.IntegridadeConfere().Should().BeTrue();
    }

    private static RespostasAdmitidas DaHabilitacaoComFamilia() => DaHabilitacao with
    {
        Definicoes = new Dictionary<string, DefinicaoDaResposta>(DaHabilitacao.Definicoes, StringComparer.Ordinal)
        {
            [CandidatoComoMembro.DadoParentesco] = Texto(),
            [CpfDoFamiliar] = Texto() with { Formato = "CPF" },
        },
        SubitensPorGrupo = new Dictionary<string, IReadOnlySet<string>>(StringComparer.Ordinal)
        {
            [Familia] = new HashSet<string>(StringComparer.Ordinal) { CandidatoComoMembro.DadoParentesco, CpfDoFamiliar },
        },
    };

    private static PreenchimentoDoCandidato FamiliaComCpfs() => PreenchimentoDoCandidato.ParaValidacao(
        OpcoesDeCursoDaInscricao.Reidratar(null, null), Respostas((Profissao, "Pescadora")),
        new Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>>(StringComparer.Ordinal)
        {
            [Familia] =
            [
                MembroComCpf("eu", CandidatoComoMembro.ProprioCandidato, PersonasDeTeste.FernandaDrumond.Valor),
                MembroComCpf("mae", "PAI_OU_MAE", PersonasDeTeste.KevinCarvalho.Valor),
                MembroComCpf("irmao", "IRMAO", PersonasDeTeste.ErickIsaacRamos.Valor),
            ],
        }, SemAceites());

    private static OcorrenciaDeGrupoInscricao MembroComCpf(string id, string parentesco, string cpf) =>
        new(id, Respostas((CandidatoComoMembro.DadoParentesco, parentesco), (CpfDoFamiliar, cpf)));

    [Fact(DisplayName = "Prazo encerrado, resposta de fora e documento ausente saem na mesma recusa, e nada muda")]
    public void Enviar_VariasCausas_SomaAsRecusasSemAlterar()
    {
        PreenchimentoDaConvocacao preenchimento = Abrir();
        ResultadoDaAvaliacaoDaInscricao avaliacao = Avaliacao(SituacaoDoDocumento.Pendente);
        DocumentoAusente ausente = new([avaliacao.Documentos.Itens[0].Documento], "mae");
        ApuracaoDoEnvio semDocumento = new(avaliacao with { Documentos = avaliacao.Documentos with { Ausentes = [ausente] } },
            SemDerivados(), DefinicoesDosDerivados, []);

        Result<ComprovanteInscricao> enviado = preenchimento.Enviar(
            Recebido("PERGUNTA_DESCONHECIDA"), DaHabilitacao, semDocumento, NoPrazo with { Agora = Inicio.AddDays(9) });

        enviado.Errors.Select(static e => e.Error.Code).Should().Equal(FormularioProcessoErrorCodes.EnvioForaDoPrazo,
            InscricaoErrorCodes.DadoForaDoFormulario, InscricaoErrorCodes.DocumentoObrigatorioAusente);
        preenchimento.EnviadoEm.Should().BeNull();
        preenchimento.Conteudo.Preenchimento.Respostas.Should().BeEmpty();
    }

    [Fact(DisplayName = "O documento obrigatório em verificação pede para esperar antes de enviar o formulário")]
    public void RecusasDoEnvio_DocumentoEmVerificacao_FalaDoFormulario()
    {
        ResultadoDaAvaliacaoDaInscricao avaliacao = Avaliacao(SituacaoDoDocumento.Pendente);
        DocumentoAusente ausente = new([avaliacao.Documentos.Itens[0].Documento], "mae");
        ApuracaoDoEnvio apuracao = new(avaliacao with { Documentos = avaliacao.Documentos with { Ausentes = [ausente] } },
            SemDerivados(), DefinicoesDosDerivados, []);

        Abrir().RecusasDoEnvio(Recebido(), DaHabilitacao, apuracao, new HashSet<(Guid, string?)> { (Exigencia, "mae") })
            .Should().ContainSingle().Which.Error.Message.Should().EndWith("para enviar o formulário.");
    }

    private static ComprovanteInscricao Enviar(PreenchimentoDaConvocacao preenchimento)
    {
        ArquivoConfirmado arquivo = new(Guid.Parse("01a12693-0000-7000-8000-0000000000a1"), Guid.Parse("01a12693-0000-7000-8000-0000000000b1"),
            Exigencia, "mae", FormatoPermitido.Pdf, 2048, new string('b', 64), Inicio);
        Result<ComprovanteInscricao> enviado = preenchimento.Enviar(Recebido(), DaHabilitacao,
            new ApuracaoDoEnvio(Avaliacao(SituacaoDoDocumento.Satisfeita), SemDerivados(), DefinicoesDosDerivados, [arquivo]), NoPrazo);

        enviado.IsSuccess.Should().BeTrue(enviado.Error?.Message);
        return enviado.Value!;
    }

    private static PreenchimentoDaConvocacao Abrir(params SituacaoDoPreenchimentoDaConvocacao[] situacoes) => Abrir(true, situacoes);

    private static PreenchimentoDaConvocacao Abrir(bool desejaNomeSocial, params SituacaoDoPreenchimentoDaConvocacao[] situacoes) =>
        PreenchimentoDaConvocacao.Abrir(Convocada(desejaNomeSocial), Convocacao, Habilitacao,
            PreenchimentoDoCandidato.Criar(OpcoesDeCursoDaInscricao.Reidratar(OfertaDoProcesso, null), Respostas([]), SemGrupos(), SemAceites()),
            situacoes, DaHabilitacao);

    private static Inscricao Convocada(bool desejaNomeSocial)
    {
        Dictionary<string, JsonElement> respostas = Respostas(("NOME", "Fernanda Drumond"), ("NOME_SOCIAL", "Ariel Drumond"), ("TELEFONE", "94999990000"));
        respostas["DESEJA_NOME_SOCIAL"] = JsonSerializer.SerializeToElement(desejaNomeSocial);
        Dictionary<string, DefinicaoDaResposta> definicoes = new(DefinicoesDasRespostas, StringComparer.Ordinal) { ["NOME"] = Texto() with { CifraIndividual = true } };
        FormularioDaInscricao formulario = FormularioDaInscricao.Reidratar(VersaoFormulario,
            PreenchimentoDoCandidato.Criar(OpcoesDeCursoDaInscricao.Reidratar(OfertaDoProcesso, null), respostas, SemGrupos(), SemAceites()),
            SemDerivados(), definicoes, FormulariosDasRespostas.Vazio);
        return Inscricao.Reidratar(InscricaoId, Processo, TitularDaInscricao.Reidratar(PersonasDeTeste.FernandaDrumond, "conta-1", "https://issuer"),
            EstadoDaInscricao.Reidratar(SituacaoInscricao.Enviada, "00000001", null), formulario, 4, new DatasDeGravacaoDaInscricao(Inicio, null));
    }

    private static PreenchimentoDoCandidato Recebido(string dado = Profissao) => PreenchimentoDoCandidato.ParaValidacao(
        OpcoesDeCursoDaInscricao.Reidratar(null, null), Respostas((dado, "Pescadora")), SemGrupos(), SemAceites());

    private static ResultadoDaAvaliacaoDaInscricao Avaliacao(SituacaoDoDocumento situacao)
    {
        DocumentoExigido renda = DocumentoExigidoDeTeste.Novo().NaFase(Convocacao.Id)
            .NoFormulario(CodigoDoFormulario.Criar(Habilitacao).Value!).ComTipo("COMPROVANTE_RENDA", "Comprovante de renda", "RENDA").Reidratar(Exigencia);
        AvaliacaoGrupo familia = new(Familia, "DADOS", Ternario.Verdadeiro, Ternario.Verdadeiro, EstadoDado.Resolvido, true, true,
            [Pessoa("eu", CandidatoComoMembro.ProprioCandidato), Pessoa("mae", "PAI_OU_MAE"), Pessoa("irmao", "IRMAO")]);
        return FormularioDeTeste.AvaliacaoDoEnvio(new(new Dictionary<string, DadoResolvido>(StringComparer.Ordinal), [], [], [familia], [])) with
        {
            Documentos = new([new DocumentoAvaliado(renda, situacao, Familia, "mae", [], Familia)],
                new Dictionary<Guid, IReadOnlyList<PendenciaDaAvaliacao>>(), [])
            {
                CodigosDosFormulariosAvaliados = [renda.FormularioCodigo],
            },
        };
    }

    private static AvaliacaoOcorrencia Pessoa(string id, string parentesco) => new(id, [], new Dictionary<string, DadoResolvido>(StringComparer.Ordinal)
    {
        [CandidatoComoMembro.DadoParentesco] = DadoResolvido.Resolvido(JsonSerializer.SerializeToElement(parentesco)),
        ["RENDA_MENSAL"] = DadoResolvido.Resolvido(JsonSerializer.SerializeToElement("1000")),
    }, EstadoDado.Resolvido);

    private static DefinicaoDaResposta Texto() => new(TipoDoValorDeResposta.Texto, Multivalorado: false, Identificador: false);
}
