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

    private static readonly EtapaProcesso Etapa = BancasDaChamadaDeTeste.Etapa(1, null);
    private static readonly RegraDeComprovacao ParaTodos = Exigir(Etapa.Id, ClassificacaoDeProtecao.Pessoal);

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

    private const string PontoDaInscricao = "INSCRICAO";

    private static SituacaoDoDocumento Situacao(DocumentosDaEtapa apurados, RegraDeComprovacao exigencia) =>
        apurados.Documentos.Single(documento => documento.Documento.Id == exigencia.DocumentoExigido!.Id).Situacao;

    // Monta as exigências do cadastro como a leitura da banca, sem nenhum documento enviado.
    private static ItensDaAnalise Analise(DocumentosDaEtapa apurados) => ItensDaAnalise.DaEtapa(Etapa.Id, Guid.CreateVersion7(),
        [.. apurados.Documentos.Select(static avaliado => new ExigenciaDoCadastro(avaliado.Documento.Id, avaliado.OcorrenciaId,
            avaliado.Documento.ExigidoNaEtapaId, avaliado.Documento.Obrigatorio, avaliado.DispensadoPeloGrupo, TemArquivo: false))],
        apurados.Comprovacao);

    private static DocumentosDaEtapa Apurar(RegraDeComprovacao[] exigencias, string? faseDoDado, params (string Dado, string Valor)[] respostas) =>
        Apurar(exigencias, faseDoDado, new AvaliacaoFormulario(Resolvidos(respostas), [], [], [], []));

    private static DocumentosDaEtapa Apurar(RegraDeComprovacao[] exigencias, string? faseDoDado, AvaliacaoFormulario formulario)
    {
        ConfiguracaoPublicada configuracao = Configuracao(exigencias);
        DadosDeFasePosterior deFasePosterior = FasePosteriorDeTeste.Da(configuracao, Etapa, faseDoDado is null ? [] : [(Dado, faseDoDado)]);
        return new DadosQueAEtapaAnalisa(null, ExigenciasDaBanca.SoDaEtapa(configuracao, Etapa.Id), configuracao,
            new Dictionary<string, ClassificacaoDeProtecao>(), deFasePosterior)
            .ApurarComDocumentos(formulario, new Dictionary<Guid, IReadOnlyList<ApresentacaoDocumento>>(), new HashSet<Guid>()).Value!;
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
