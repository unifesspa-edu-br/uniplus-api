namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Services;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Testes.Compartilhado.ExigenciaDaEtapaDeTeste;

/// <summary>
/// A exigência que depende de dado de fase posterior à da etapa não é decidida pela banca nem conta para o resultado (UNI-REQ-0070,
/// UNI-REQ-0077); a que só espera uma resposta continua pedindo decisão.
/// </summary>
public sealed class ExigenciaDeFasePosteriorNaEtapaTests
{
    private const string Dado = "SITUACAO_DO_VINCULO";
    private const string Nascimento = "DATA_NASCIMENTO";
    private const string FaixaEtaria = "FAIXA_ETARIA";
    private const string Familia = "FAMILIA";
    private const string Parentesco = "PARENTESCO";
    private const string Habilitacao = "HABILITACAO";
    private const string Matricula = "MATRICULA";
    private const string DadoDoFamiliar = "SITUACAO_DO_FAMILIAR";

    private static readonly EtapaProcesso Etapa = BancasDaChamadaDeTeste.Etapa(1, null);
    private static readonly RegraDeComprovacao ParaTodos = Exigir(Etapa.Id, ClassificacaoDeProtecao.Pessoal);
    private static readonly (string Dado, string Fase)[] CatalogoDosDoisDados = [(Dado, Matricula), (DadoDoFamiliar, Matricula)];

    [Fact(DisplayName = "A exigência que depende de fase posterior não pede decisão nem conta para o resultado")]
    public void DadoDeFasePosterior_NaoPedeDecisaoNemContaParaOResultado()
    {
        RegraDeComprovacao bloqueada = Exigir(Etapa.Id, ClassificacaoDeProtecao.Pessoal, (Dado, "ATIVO"));

        DocumentosDaEtapa apurados = Apurar([ParaTodos, bloqueada], Matricula);

        Situacao(apurados, bloqueada).Should().Be(SituacaoDoDocumento.DependeDeFasePosterior);
        ItensDaAnalise analise = Analise(apurados);
        ItemDaAnalise item = analise.ADecidir.Should().ContainSingle().Subject;
        item.ExigenciaId.Should().Be(ParaTodos.DocumentoExigido!.Id);
        CalculoDoResultadoDasExigencias.Calcular(analise, [new(item.ItemId, "ACEITO", null, null, null, null, null)])
            .Should().Be(ResultadoDasExigencias.TodasAtendidas);
    }

    [Theory(DisplayName = "A exigência indefinida só por falta de resposta continua pedindo decisão, e a recusa dela indefere")]
    [InlineData(Habilitacao)]
    [InlineData(PontoDaInscricao)]
    [InlineData("FASE_FORA_DO_CRONOGRAMA")]
    [InlineData(null)]
    public void DadoQueNaoEDeFasePosterior_ContinuaPedindoDecisao(string? faseDoCatalogo)
    {
        RegraDeComprovacao indefinida = Exigir(Etapa.Id, ClassificacaoDeProtecao.Pessoal, (Dado, "ATIVO"));

        DocumentosDaEtapa apurados = Apurar([indefinida], faseDoCatalogo);

        Situacao(apurados, indefinida).Should().Be(SituacaoDoDocumento.PodeSerExigido);
        ItensDaAnalise analise = Analise(apurados);
        Guid item = analise.ADecidir.Should().ContainSingle().Which.ItemId;
        CalculoDoResultadoDasExigencias.Calcular(analise, [new(item, "NAO_ACEITO", null, null, null, null, null)])
            .Should().Be(ResultadoDasExigencias.ComExigenciaNaoAtendida);
    }

    [Fact(DisplayName = "O dado de fase posterior já informado decide a exigência")]
    public void DadoDeFasePosteriorJaInformado_DecideAExigencia()
    {
        RegraDeComprovacao exigencia = Exigir(Etapa.Id, ClassificacaoDeProtecao.Pessoal, (Dado, "ATIVO"));

        DocumentosDaEtapa apurados = Apurar([exigencia], Matricula, (Dado, "ATIVO"));

        Situacao(apurados, exigencia).Should().Be(SituacaoDoDocumento.Pendente);
        Analise(apurados).ADecidir.Should().ContainSingle();
    }

    [Fact(DisplayName = "A exigência que uma resposta conhecida já torna devida se decide, ainda que cite dado de fase posterior")]
    public void OutraAlternativaJaCumprida_DecideAExigencia()
    {
        RegraDeComprovacao exigencia = Exigir(Etapa.Id, ClassificacaoDeProtecao.Pessoal, (Dado, "ATIVO"), (Parentesco, "MAE"));

        Situacao(Apurar([exigencia], Matricula, (Parentesco, "MAE")), exigencia).Should().Be(SituacaoDoDocumento.Pendente);
    }

    [Theory(DisplayName = "O dado perguntado, ou calculado do que se pergunta, em formulário de fase posterior bloqueia a exigência")]
    [InlineData(Nascimento)]
    [InlineData(FaixaEtaria)]
    public void DadoDeFormularioDeFasePosterior_Bloqueia(string dado)
    {
        RegraDeComprovacao exigencia = Exigir(Etapa.Id, ClassificacaoDeProtecao.Pessoal, (dado, "18"));

        Situacao(Apurar([exigencia], faseDoDado: null), exigencia).Should().Be(SituacaoDoDocumento.DependeDeFasePosterior);
    }

    [Fact(DisplayName = "A exigência por pessoa de um grupo que só a fase posterior pergunta não pede decisão")]
    public void GrupoDeFormularioDeFasePosterior_NaoPedeDecisao()
    {
        RegraDeComprovacao porMembro = PorMembro(Familia, Etapa.Id, ClassificacaoDeProtecao.Pessoal);

        Analise(Apurar([porMembro], faseDoDado: null)).ADecidir.Should().BeEmpty();
    }

    [Theory(DisplayName = "A exigência por pessoa usa os dados de cada uma para saber se ainda depende de fase posterior")]
    [InlineData(null, SituacaoDoDocumento.DependeDeFasePosterior)]
    [InlineData("ATIVO", SituacaoDoDocumento.Pendente)]
    public void ExigenciaPorPessoa_UsaOsDadosDeCadaUma(string? daPessoa, SituacaoDoDocumento esperada)
    {
        RegraDeComprovacao porMembro = PorMembro(Familia, Etapa.Id, ClassificacaoDeProtecao.Pessoal, (Dado, "ATIVO"));
        AvaliacaoOcorrencia pessoa = new("pessoa-1", [], daPessoa is null ? Resolvidos() : Resolvidos((Dado, daPessoa)), EstadoDado.Resolvido);
        AvaliacaoGrupo grupo = new(Familia, "PAGINA", Ternario.Verdadeiro, Ternario.Falso, EstadoDado.Resolvido,
            ContagemValida: true, OcorrenciaDoCandidatoValida: true, [pessoa]);

        DocumentosDaEtapa apurados = Apurar([porMembro], Matricula, new AvaliacaoFormulario(Resolvidos(), [], [], [grupo], []));

        Situacao(apurados, porMembro).Should().Be(esperada);
    }

    [Fact(DisplayName = "Sem resposta do vínculo no envio, a exigência de fase posterior não conta na decisão")]
    public void ExigenciaSemRespostaDoVinculo_AguardaFasePosterior_NaoContaNaDecisao()
    {
        RegraDeComprovacao exigencia = ExigenciaComVinculo(null);
        DocumentosDaEtapa apurados = ApurarComVinculo(exigencia, FormularioComVinculo(), new HashSet<Guid> { exigencia.DocumentoExigido!.Id });

        Situacao(apurados, exigencia).Should().Be(SituacaoDoDocumento.DependeDeFasePosterior);
        Analise(apurados).ADecidir.Should().BeEmpty();
        CalculoDoResultadoDasExigencias.Calcular(Analise(apurados), []).Should().Be(ResultadoDasExigencias.TodasAtendidas);
    }

    [Fact(DisplayName = "Com resposta de ausência de vínculo no envio, a exigência não espera a fase posterior")]
    public void ExigenciaComRespostaSemVinculo_NaoAguardaFasePosterior()
    {
        RegraDeComprovacao exigencia = ExigenciaComVinculo(null);
        DocumentosDaEtapa apurados = ApurarComVinculo(exigencia, FormularioComVinculo(), new HashSet<Guid>());

        apurados.Documentos.Should().BeEmpty();
        Analise(apurados).ADecidir.Should().BeEmpty();
    }

    [Fact(DisplayName = "Sem resposta do vínculo no envio, a exigência por membro aguarda a fase posterior")]
    public void ExigenciaPorMembroSemRespostaDoVinculo_AguardaFasePosterior()
    {
        RegraDeComprovacao exigencia = ExigenciaComVinculo(Familia);
        AvaliacaoOcorrencia pessoa = new("pessoa-1", [], Resolvidos(), EstadoDado.Resolvido);
        AvaliacaoGrupo grupo = new(Familia, "PAGINA", Ternario.Verdadeiro, Ternario.Falso, EstadoDado.Resolvido, true, true, [pessoa]);
        AvaliacaoFormulario formulario = new(FormularioComVinculo().Dados, [], [], [grupo], []);

        DocumentosDaEtapa apurados = ApurarComVinculo(exigencia, formulario, new HashSet<Guid> { exigencia.DocumentoExigido!.Id });

        Situacao(apurados, exigencia).Should().Be(SituacaoDoDocumento.DependeDeFasePosterior);
        Analise(apurados).ADecidir.Should().BeEmpty();
    }

    [Fact(DisplayName = "A espera vale só para a pessoa sem resposta: quem não tem a condição não é exigido e quem tem fica pendente")]
    public void EsperaValeSoParaQuemNaoTemResposta()
    {
        RegraDeComprovacao porMembro = PorMembro(Familia, Etapa.Id, ClassificacaoDeProtecao.Pessoal, (Dado, "ATIVO"));
        AvaliacaoFormulario formulario = FormularioDaFamilia(Pessoa("ana"), Pessoa("bruno", (Dado, "INATIVO")), Pessoa("carla", (Dado, "ATIVO")));

        DocumentosDaEtapa apurados = Apurar([porMembro], Matricula, formulario);

        Situacao(apurados, porMembro, "ana").Should().Be(SituacaoDoDocumento.DependeDeFasePosterior);
        Situacao(apurados, porMembro, "carla").Should().Be(SituacaoDoDocumento.Pendente);
        apurados.Documentos.Should().NotContain(documento => documento.OcorrenciaId == "bruno");
        ItensDaAnalise analise = Analise(apurados);
        ItemDaAnalise item = analise.ADecidir.Should().ContainSingle().Which;
        item.OcorrenciaId.Should().Be("carla");
        CalculoDoResultadoDasExigencias.Calcular(analise, [new(item.ItemId, "NAO_ACEITO", null, null, null, null, null)])
            .Should().Be(ResultadoDasExigencias.ComExigenciaNaoAtendida);
    }

    [Fact(DisplayName = "O arquivo da pessoa à espera põe a falta dela na decisão; o de quem não é exigida não entra")]
    public void ArquivoDaPessoaSemRespostaEntraNaDecisao()
    {
        RegraDeComprovacao porMembro = PorMembro(Familia, Etapa.Id, ClassificacaoDeProtecao.Pessoal, (Dado, "ATIVO"));
        AvaliacaoFormulario formulario = FormularioDaFamilia(Pessoa("ana"), Pessoa("bruno", (Dado, "INATIVO")), Pessoa("carla", (Dado, "ATIVO")));
        IReadOnlyDictionary<Guid, IReadOnlyList<ApresentacaoDocumento>> daAna = Arquivo(porMembro, "ana");
        IReadOnlyDictionary<Guid, IReadOnlyList<ApresentacaoDocumento>> doBruno = Arquivo(porMembro, "bruno");

        ItensDaAnalise comArquivoDaAna = Analise(Apurar([porMembro], Matricula, formulario, daAna), daAna);
        comArquivoDaAna.ADecidir.Select(item => item.OcorrenciaId).Should().BeEquivalentTo(["ana", "carla"]);
        ItensDaAnalise comArquivoDeBruno = Analise(Apurar([porMembro], Matricula, formulario, doBruno), doBruno);
        comArquivoDeBruno.ADecidir.Select(item => item.OcorrenciaId).Should().Equal("carla");
    }

    [Fact(DisplayName = "Com a resposta de cada pessoa, ninguém fica à espera da fase posterior")]
    public void TodasComResposta_NinguemFicaAEspera()
    {
        RegraDeComprovacao porMembro = PorMembro(Familia, Etapa.Id, ClassificacaoDeProtecao.Pessoal, (Dado, "ATIVO"));
        AvaliacaoFormulario formulario = FormularioDaFamilia(Pessoa("ana", (Dado, "ATIVO")), Pessoa("bruno", (Dado, "INATIVO")), Pessoa("carla", (Dado, "ATIVO")));

        DocumentosDaEtapa apurados = Apurar([porMembro], Matricula, formulario);

        apurados.Documentos.Should().NotContain(documento => documento.Situacao == SituacaoDoDocumento.DependeDeFasePosterior);
        Analise(apurados).ADecidir.Select(item => item.OcorrenciaId).Should().BeEquivalentTo(["ana", "carla"]);
    }

    [Fact(DisplayName = "O familiar que atende à condição e apresenta o arquivo fica satisfeito")]
    public void FamiliarComRespostaEArquivo_FicaSatisfeito()
    {
        RegraDeComprovacao porMembro = PorMembro(Familia, Etapa.Id, ClassificacaoDeProtecao.Pessoal, (Dado, "ATIVO"));
        AvaliacaoFormulario formulario = FormularioDaFamilia(Pessoa("carla", (Dado, "ATIVO")));
        IReadOnlyDictionary<Guid, IReadOnlyList<ApresentacaoDocumento>> daCarla = Arquivo(porMembro, "carla");

        DocumentosDaEtapa apurados = Apurar([porMembro], Matricula, formulario, daCarla);

        Situacao(apurados, porMembro, "carla").Should().Be(SituacaoDoDocumento.Satisfeita);
        Analise(apurados, daCarla).ADecidir.Select(item => item.OcorrenciaId).Should().Equal("carla");
    }

    [Fact(DisplayName = "Na regra E, com a condição da candidata falsa, ninguém é exigido")]
    public void RegraE_CandidataFalsa_NinguemEExigido()
    {
        RegraDeComprovacao regra = RegraE();
        DocumentosDaEtapa apurados = Apurar([regra], CatalogoDosDoisDados, FormularioDaFamilia(false, ("sem", null), ("nao", false), ("sim", true)));

        apurados.Documentos.Should().BeEmpty();
    }

    [Fact(DisplayName = "Na regra E, com a condição da candidata verdadeira, decide a condição de cada familiar")]
    public void RegraE_CandidataVerdadeira_DecideACadaFamiliar()
    {
        RegraDeComprovacao regra = RegraE();
        DocumentosDaEtapa apurados = Apurar([regra], CatalogoDosDoisDados, FormularioDaFamilia(true, ("sem", null), ("nao", false), ("sim", true)));

        Situacao(apurados, regra, "sem").Should().Be(SituacaoDoDocumento.DependeDeFasePosterior);
        Situacao(apurados, regra, "sim").Should().Be(SituacaoDoDocumento.Pendente);
        apurados.Documentos.Should().NotContain(documento => documento.OcorrenciaId == "nao");
    }

    [Fact(DisplayName = "Na regra E, com a condição da candidata ausente e de fase posterior, o familiar sem a resposta esperada fica à espera")]
    public void RegraE_CandidataAusente_EsperaQuemNaoTemAResposta()
    {
        RegraDeComprovacao regra = RegraE();
        DocumentosDaEtapa apurados = Apurar([regra], CatalogoDosDoisDados, FormularioDaFamilia(null, ("sem", null), ("nao", false), ("sim", true)));

        Situacao(apurados, regra, "sem").Should().Be(SituacaoDoDocumento.DependeDeFasePosterior);
        Situacao(apurados, regra, "sim").Should().Be(SituacaoDoDocumento.DependeDeFasePosterior);
        apurados.Documentos.Should().NotContain(documento => documento.OcorrenciaId == "nao");
    }

    [Fact(DisplayName = "Na regra OU, com a condição da candidata falsa, decide a condição de cada familiar")]
    public void RegraOu_CandidataFalsa_DecideACadaFamiliar()
    {
        RegraDeComprovacao regra = RegraOu();
        DocumentosDaEtapa apurados = Apurar([regra], CatalogoDosDoisDados, FormularioDaFamilia(false, ("sem", null), ("nao", false), ("sim", true)));

        Situacao(apurados, regra, "sem").Should().Be(SituacaoDoDocumento.DependeDeFasePosterior);
        Situacao(apurados, regra, "sim").Should().Be(SituacaoDoDocumento.Pendente);
        apurados.Documentos.Should().NotContain(documento => documento.OcorrenciaId == "nao");
    }

    [Fact(DisplayName = "Na regra OU, com a condição da candidata verdadeira, todas as pessoas são exigidas")]
    public void RegraOu_CandidataVerdadeira_TodasExigidas()
    {
        RegraDeComprovacao regra = RegraOu();
        DocumentosDaEtapa apurados = Apurar([regra], CatalogoDosDoisDados, FormularioDaFamilia(true, ("sem", null), ("nao", false), ("sim", true)));

        apurados.Documentos.Should().NotContain(documento => documento.Situacao == SituacaoDoDocumento.DependeDeFasePosterior);
        Analise(apurados).ADecidir.Select(item => item.OcorrenciaId).Should().BeEquivalentTo(["sem", "nao", "sim"]);
    }

    [Fact(DisplayName = "Na regra OU, com a condição da candidata ausente e de fase posterior, só a resposta que exige já decide")]
    public void RegraOu_CandidataAusente_SoARespostaQueExigeJaDecide()
    {
        RegraDeComprovacao regra = RegraOu();
        DocumentosDaEtapa apurados = Apurar([regra], CatalogoDosDoisDados, FormularioDaFamilia(null, ("sem", null), ("nao", false), ("sim", true)));

        Situacao(apurados, regra, "sim").Should().Be(SituacaoDoDocumento.Pendente);
        Situacao(apurados, regra, "sem").Should().Be(SituacaoDoDocumento.DependeDeFasePosterior);
        Situacao(apurados, regra, "nao").Should().Be(SituacaoDoDocumento.DependeDeFasePosterior);
    }

    private static RegraDeComprovacao ExigenciaComVinculo(string? grupo)
    {
        DocumentoExigido documento = DocumentoExigidoDeTeste.Novo().NaEtapa(Etapa.Id).Condicional([
            CondicaoGatilho.Criar(0, ExigenciasDoVinculoAtivo.CodigoDoDado, Operador.Igual, JsonSerializer.SerializeToElement(true)).Value!,
            CondicaoGatilho.Criar(0, Dado, Operador.Igual, JsonSerializer.SerializeToElement("ATIVO")).Value!,
        ]).Criar().Value!;
        return RegraDeComprovacao.CriarRegraDeDocumento(documento, 0, grupoDoFormularioParaRepeticao: grupo).Value!;
    }

    private static AvaliacaoFormulario FormularioComVinculo() => new(
        new Dictionary<string, DadoResolvido>(StringComparer.Ordinal)
        { [ExigenciasDoVinculoAtivo.CodigoDoDado] = DadoResolvido.Resolvido(JsonSerializer.SerializeToElement(false)) }, [], [], [], []);

    private static DocumentosDaEtapa ApurarComVinculo(RegraDeComprovacao exigencia, AvaliacaoFormulario formulario, IReadOnlySet<Guid> semVinculo)
    {
        ConfiguracaoPublicada configuracao = Configuracao([exigencia]);
        DadosDeFasePosterior posterior = FasePosteriorDeTeste.Da(configuracao, Etapa, [(Dado, Matricula)]);
        return new DadosQueAEtapaAnalisa(null, ExigenciasDaBanca.SoDaEtapa(configuracao, Etapa.Id), configuracao,
            new Dictionary<string, ClassificacaoDeProtecao>(), posterior)
            .ApurarComDocumentos(formulario, new Dictionary<Guid, IReadOnlyList<ApresentacaoDocumento>>(), semVinculo).Value!;
    }

    private static AvaliacaoOcorrencia Pessoa(string identificacao, params (string Dado, string Valor)[] dados) =>
        new(identificacao, [], Resolvidos(dados), EstadoDado.Resolvido);

    private static AvaliacaoFormulario FormularioDaFamilia(params AvaliacaoOcorrencia[] pessoas) => new(Resolvidos(), [], [],
        [new AvaliacaoGrupo(Familia, "PAGINA", Ternario.Verdadeiro, Ternario.Falso, EstadoDado.Resolvido, true, true, pessoas)], []);

    private static AvaliacaoFormulario FormularioDaFamilia(bool? daCandidata, params (string Pessoa, bool? DoFamiliar)[] membros) => new(
        daCandidata is null ? Resolvidos() : new Dictionary<string, DadoResolvido>(StringComparer.Ordinal) { [Dado] = ResolvidoDe(daCandidata.Value) }, [], [],
        [new AvaliacaoGrupo(Familia, "PAGINA", Ternario.Verdadeiro, Ternario.Falso, EstadoDado.Resolvido, true, true,
            [.. membros.Select(membro => new AvaliacaoOcorrencia(membro.Pessoa, [], DadosDoMembro(membro.DoFamiliar), EstadoDado.Resolvido))])], []);

    private static Dictionary<string, DadoResolvido> DadosDoMembro(bool? doFamiliar) =>
        doFamiliar is null ? Resolvidos() : new Dictionary<string, DadoResolvido>(StringComparer.Ordinal) { [DadoDoFamiliar] = ResolvidoDe(doFamiliar.Value) };

    private static DadoResolvido ResolvidoDe(bool valor) => DadoResolvido.Resolvido(JsonSerializer.SerializeToElement(valor));

    private static RegraDeComprovacao RegraE() => RegraCom([(0, Dado), (0, DadoDoFamiliar)]);

    private static RegraDeComprovacao RegraOu() => RegraCom([(0, Dado), (1, DadoDoFamiliar)]);

    private static RegraDeComprovacao RegraCom(params (int Clausula, string Dado)[] condicoes)
    {
        DocumentoExigido documento = DocumentoExigidoDeTeste.Novo().NaEtapa(Etapa.Id).Condicional([.. condicoes.Select(
            static condicao => CondicaoGatilho.Criar(condicao.Clausula, condicao.Dado, Operador.Igual, JsonSerializer.SerializeToElement(true)).Value!)]).Criar().Value!;
        return RegraDeComprovacao.CriarRegraDeDocumento(documento, 0, grupoDoFormularioParaRepeticao: Familia).Value!;
    }

    private static Dictionary<Guid, IReadOnlyList<ApresentacaoDocumento>> Arquivo(RegraDeComprovacao exigencia, string pessoa) =>
        new() { [exigencia.DocumentoExigido!.Id] = [new ApresentacaoDocumento(Guid.CreateVersion7(), null, pessoa)] };

    private const string PontoDaInscricao = "INSCRICAO";

    private static SituacaoDoDocumento Situacao(DocumentosDaEtapa apurados, RegraDeComprovacao exigencia) =>
        apurados.Documentos.Single(documento => documento.Documento.Id == exigencia.DocumentoExigido!.Id).Situacao;

    private static SituacaoDoDocumento Situacao(DocumentosDaEtapa apurados, RegraDeComprovacao exigencia, string? ocorrenciaId) =>
        apurados.Documentos.Single(documento => documento.Documento.Id == exigencia.DocumentoExigido!.Id && documento.OcorrenciaId == ocorrenciaId).Situacao;

    // Monta as exigências do cadastro como a leitura da banca, sem nenhum documento enviado.
    private static ItensDaAnalise Analise(DocumentosDaEtapa apurados) => Analise(apurados, new Dictionary<Guid, IReadOnlyList<ApresentacaoDocumento>>());

    private static ItensDaAnalise Analise(DocumentosDaEtapa apurados, IReadOnlyDictionary<Guid, IReadOnlyList<ApresentacaoDocumento>> apresentacoes) => ItensDaAnalise.DaEtapa(Etapa.Id, Guid.CreateVersion7(),
        [.. apurados.Documentos.Select(avaliado => new ExigenciaDoCadastro(avaliado.Documento.Id, avaliado.OcorrenciaId,
            avaliado.Documento.ExigidoNaEtapaId, avaliado.Documento.Obrigatorio, avaliado.DispensadoPeloGrupo,
            TemArquivo: apresentacoes.TryGetValue(avaliado.Documento.Id, out IReadOnlyList<ApresentacaoDocumento>? enviadas)
                && enviadas.Any(enviada => enviada.OcorrenciaId == avaliado.OcorrenciaId)))],
        apurados.Comprovacao);

    private static DocumentosDaEtapa Apurar(RegraDeComprovacao[] exigencias, string? faseDoDado, params (string Dado, string Valor)[] respostas) =>
        Apurar(exigencias, faseDoDado, new AvaliacaoFormulario(Resolvidos(respostas), [], [], [], []));

    private static DocumentosDaEtapa Apurar(RegraDeComprovacao[] exigencias, string? faseDoDado, AvaliacaoFormulario formulario) =>
        Apurar(exigencias, faseDoDado is null ? [] : [(Dado, faseDoDado)], formulario, new Dictionary<Guid, IReadOnlyList<ApresentacaoDocumento>>());

    private static DocumentosDaEtapa Apurar(RegraDeComprovacao[] exigencias, string? faseDoDado, AvaliacaoFormulario formulario,
        IReadOnlyDictionary<Guid, IReadOnlyList<ApresentacaoDocumento>> apresentacoes) =>
        Apurar(exigencias, faseDoDado is null ? [] : [(Dado, faseDoDado)], formulario, apresentacoes);

    private static DocumentosDaEtapa Apurar(RegraDeComprovacao[] exigencias, (string Dado, string Fase)[] catalogo, AvaliacaoFormulario formulario) =>
        Apurar(exigencias, catalogo, formulario, new Dictionary<Guid, IReadOnlyList<ApresentacaoDocumento>>());

    private static DocumentosDaEtapa Apurar(RegraDeComprovacao[] exigencias, (string Dado, string Fase)[] catalogo, AvaliacaoFormulario formulario,
        IReadOnlyDictionary<Guid, IReadOnlyList<ApresentacaoDocumento>> apresentacoes)
    {
        ConfiguracaoPublicada configuracao = Configuracao(exigencias);
        DadosDeFasePosterior deFasePosterior = FasePosteriorDeTeste.Da(configuracao, Etapa, catalogo);
        return new DadosQueAEtapaAnalisa(null, ExigenciasDaBanca.SoDaEtapa(configuracao, Etapa.Id), configuracao,
            new Dictionary<string, ClassificacaoDeProtecao>(), deFasePosterior)
            .ApurarComDocumentos(formulario, apresentacoes, new HashSet<Guid>()).Value!;
    }

    /// <summary>Inscrição, habilitação, em que a etapa acontece, e matrícula, com um formulário que pergunta a data de nascimento e a família.</summary>
    private static ConfiguracaoPublicada Configuracao(RegraDeComprovacao[] exigencias)
    {
        FaseCronograma matricula = FaseDeTeste.Criar(3, Matricula);
        FaseCronograma[] fases = [FormularioDeTeste.FaseDeInscricao(1), BancasDaChamadaDeTeste.Fase(), matricula];
        FormularioProcesso formulario = FormularioProcesso.Criar(
            FormularioDeTeste.DeclaradoNoPapel(PapelDoFormularioDeTeste.Habilitacao, matricula.Id), CronogramaDoProcesso.Do(fases), null,
            FormularioDeTeste.Paginas(PapelDoFormularioDeTeste.Habilitacao)).Value!;
        ConfiguracaoPublicada versao = VersoesPublicadasDeTeste.Versao([formulario],
            [DadoColetadoDeTeste.Coletando(Nascimento, 1).NoFormulario(formulario).Construir()],
            [GrupoColetadoDeTeste.Agrupando(Familia, 2).ComCampos(DadoColetadoDeTeste.Coletando(Parentesco, 1).Construir())
                .NoFormulario(formulario).Construir()], fases);
        return ConfiguracaoPublicadaDeTeste.ComExigencias(versao, exigencias);
    }

    private static Dictionary<string, DadoResolvido> Resolvidos(params (string Dado, string Valor)[] dados) => dados.ToDictionary(
        static dado => dado.Dado, static dado => DadoResolvido.Resolvido(JsonSerializer.SerializeToElement(dado.Valor)), StringComparer.Ordinal);
}
