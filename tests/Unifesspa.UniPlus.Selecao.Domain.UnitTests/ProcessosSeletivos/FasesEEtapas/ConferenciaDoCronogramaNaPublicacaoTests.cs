namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.FasesEEtapas;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ConferenciaDaConfiguracao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Edicao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Cenarios;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using Xunit;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities.ApoioDaPublicacaoDoProcessoSeletivo;

/// <summary>
/// O que a conferência da configuração devolve para o cronograma e as etapas quando as declarações têm mais de uma causa:
/// a primeira, na ordem de posição, e a etapa que declara uma fase que o cronograma não tem.
/// </summary>
public sealed class ConferenciaDoCronogramaNaPublicacaoTests
{
    // Sem formulário: com ele, a fase que o formulário cita não pode sair do cronograma.
    private static ProcessoSeletivo ProcessoComCronograma(params FaseCronograma[] fases)
    {
        ProcessoSeletivo processo = ProcessoSeletivo.Criar(
            "PS", TiposDeProcessoDeTeste.Sisu, OrigemCandidatos.ImportacaoExterna, Guid.NewGuid(),
            UnidadeAdministradoraSnapshot.Criar("CEPS", "CEPS", "ceps", "Centro de Processos Seletivos", "ADMINISTRATIVA").Value!,
            LocalidadeRegente.Criar("1504208", "Marabá", "PA").Value!, identificadorLegivel: IdentificadoresDeTeste.Novo());
        ConferenciasDasBancasPorChave conferencias = new(fases.SelectMany(static fase => fase.BancasRequeridas).Select(static banca =>
            new ConferenciaDaBancaDeclarada(banca.Chave, [ModalidadeDaConvocacaoCopiada.Criar("AC", Guid.CreateVersion7())], [])));
        Aceitar(processo.DefinirCronogramaFases(fases, [], conferencias));

        return processo;
    }

    private static ProcessoSeletivo ProcessoComEtapas(params EtapaProcesso[] etapas)
    {
        ProcessoSeletivo processo = ProcessoComCronograma(FaseConforme());
        Aceitar(processo.DefinirEtapas(etapas, new([])));

        return processo;
    }

    private static void Aceitar(Result resultado) =>
        resultado.IsSuccess.Should().BeTrue(string.Join(", ", resultado.Errors.Select(static e => e.Error.Code)));

    private static DomainError? Pendencia(ProcessoSeletivo processo) => Pendencia(processo, processo.Declaracao());

    private static DomainError? Pendencia(ProcessoSeletivo processo, ConfiguracaoDeclarada lida) =>
        PonteiroNoDocumento.Converter(ConfiguracaoAptaACongelar.Conferir(processo.Id, lida, CadastrosDeTeste.Para(processo)).Errors, OrigemNoDocumento.Identidade)
            .Where(static causa => causa.Error.Code != "ProcessoSeletivo.ConformidadeInsuficiente"
                && causa.Error.Code != "Etapa.CondicaoDoPublicoImpossivel"
                && causa.Field is not null
                && (causa.Field.StartsWith("/cronograma", StringComparison.Ordinal) || causa.Field.StartsWith("/etapas", StringComparison.Ordinal)))
            .Select(static causa => causa.Error)
            .FirstOrDefault();

    [Fact(DisplayName = "A etapa carregada com uma fase fora do cronograma é recusada na publicação, sem repetir o nome da etapa nem o código da fase")]
    public void Publicacao_EtapaComFaseForaDoCronograma_Recusa()
    {
        ProcessoSeletivo processo = ProcessoComCronograma(new ModeloDeFase("OUTRA_FASE", 1).Criar());
        ConfiguracaoDeclarada lida = ConfiguracaoLidaBuilder.Do(processo)
            .ComEtapa(EtapaDaProvaObjetiva("Prova", CaraterEtapa.Classificatoria, 1m, faseCodigo: "RESULTADO_FINAL")).Montar();

        DomainError? pendencia = Pendencia(processo, lida);

        pendencia!.Code.Should().Be("ProcessoSeletivo.EtapaSemFaseNoCronograma");
        pendencia.Message.Should().Contain("fase que não está no cronograma").And.NotContain("Prova").And.NotContain("RESULTADO_FINAL");
    }

    [Theory]
    [InlineData("1.5", Unifesspa.UniPlus.Regras.Enums.Operador.Igual)]
    [InlineData("9223372036854775808", Unifesspa.UniPlus.Regras.Enums.Operador.MaiorIgual)]
    [InlineData("[1,\"AC\"]", Unifesspa.UniPlus.Regras.Enums.Operador.AlgumDe)]
    public void Publicacao_AlternativaComValorIlegivel_RecusaComparacao(string valor, Unifesspa.UniPlus.Regras.Enums.Operador operador)
    {
        ProcessoSeletivo processo = ProcessoComEtapas(
            EtapaDaProvaObjetiva("Prova", CaraterEtapa.Classificatoria, 1m, faseCodigo: "RESULTADO_FINAL"));
        Unifesspa.UniPlus.Regras.ValueObjects.CondicaoDnf invalida = Unifesspa.UniPlus.Regras.ValueObjects.CondicaoDnf.Criar("MODALIDADE", operador, System.Text.Json.JsonDocument.Parse(valor).RootElement).Value!;
        Unifesspa.UniPlus.Regras.ValueObjects.CondicaoDnf valida = Unifesspa.UniPlus.Regras.ValueObjects.CondicaoDnf.Criar("MODALIDADE", Unifesspa.UniPlus.Regras.Enums.Operador.Igual, System.Text.Json.JsonSerializer.SerializeToElement("AC")).Value!;
        processo.Etapas.Single().DefinirCondicaoDoPublico(Unifesspa.UniPlus.Regras.ValueObjects.PredicadoDnf.CriarDeCondicoesAgrupadas([(0, invalida), (1, valida)]).Value!);

        IReadOnlyList<FieldError> causas = ConfiguracaoAptaACongelar.Conferir(processo.Id, processo.Declaracao(), CadastrosDeTeste.Para(processo)).Errors;

        causas.Should().Contain(erro => erro.Field == "etapas[0].condicaoDoPublico[0][0]" && erro.Error.Code == "PredicadoDnf.ValorIncompativelComTipo");
    }

    [Fact]
    public void Publicacao_DadoMaiorQueLimiteDoEnvelope_RecusaComparacao()
    {
        ProcessoSeletivo processo = ProcessoComEtapas(
            EtapaDaProvaObjetiva("Prova", CaraterEtapa.Classificatoria, 1m, faseCodigo: "RESULTADO_FINAL"));
        Unifesspa.UniPlus.Regras.ValueObjects.CondicaoDnf condicao = Unifesspa.UniPlus.Regras.ValueObjects.CondicaoDnf.Criar(
            new string('A', 51), Unifesspa.UniPlus.Regras.Enums.Operador.Igual, System.Text.Json.JsonSerializer.SerializeToElement("AC")).Value!;
        processo.Etapas.Single().DefinirCondicaoDoPublico(Unifesspa.UniPlus.Regras.ValueObjects.PredicadoDnf.CriarDeCondicoesAgrupadas([(0, condicao)]).Value!);

        IReadOnlyList<FieldError> causas = ConfiguracaoAptaACongelar.Conferir(processo.Id, processo.Declaracao(), CadastrosDeTeste.Para(processo)).Errors;

        causas.Should().Contain(erro => erro.Field == "etapas[0].condicaoDoPublico[0][0]" && erro.Error.Code == "PredicadoDnf.DadoDesconhecido");
    }

    [Fact]
    public void Publicacao_CondicaoSemModalidadeOferecida_RecusaNoCampoDaEtapa()
    {
        ProcessoSeletivo processo = ProcessoComEtapas(
            EtapaDaProvaObjetiva("Prova", CaraterEtapa.Classificatoria, 1m, faseCodigo: "RESULTADO_FINAL"));
        IReadOnlyList<FieldError> causas = ConfiguracaoAptaACongelar.Conferir(processo.Id, processo.Declaracao(), CadastrosDeTeste.Para(processo)).Errors;
        FieldError causa = causas.Should().ContainSingle(erro => erro.Error.Code == "Etapa.CondicaoDoPublicoImpossivel").Subject;
        causa.Field.Should().Be("etapas[0].condicaoDoPublico");
    }

    [Fact(DisplayName = "Com várias etapas sem fase declarada, a recusa é a da etapa de menor posição")]
    public void Publicacao_EtapasSemFase_RecusaAPrimeira()
    {
        ProcessoSeletivo processo = ProcessoComEtapas(
            EtapaDaProvaObjetiva("Prova", CaraterEtapa.Classificatoria, 1m, ordem: 1, faseCodigo: "RESULTADO_FINAL"),
            EtapaDaProvaObjetiva("Redação", CaraterEtapa.Classificatoria, 1m, ordem: 2),
            EtapaDaProvaObjetiva("Entrevista", CaraterEtapa.Classificatoria, 1m, ordem: 3));

        DomainError? pendencia = Pendencia(processo);

        pendencia!.Code.Should().Be("ProcessoSeletivo.EtapaSemFaseDeclarada");
        pendencia.Message.Should().Contain("'Redação'").And.NotContain("Entrevista");
    }

    [Fact(DisplayName = "Com várias fases sem unidade responsável, a recusa é a da fase de menor posição")]
    public void Publicacao_FasesSemUnidade_RecusaAPrimeira()
    {
        ProcessoSeletivo processo = ProcessoComCronograma(
            HomologacaoDasInscricoesDeTeste.FaseQueHomologaComRecurso(1, "RESULTADO"),
            new ModeloDeFase("MATRICULA", 2) { ComUnidade = false, Nome = "Matrícula" }.Criar(),
            new ModeloDeFase("RECURSO", 3) { ComUnidade = false, Nome = "Recurso" }.Criar());
        ContagemDePrazosDeTeste.DeclararConvencao(processo);

        DomainError? pendencia = Pendencia(processo);

        pendencia!.Code.Should().Be("ProcessoSeletivo.FaseSemUnidadeResponsavel");
        pendencia.Message.Should().Contain("'Matrícula'").And.NotContain("'Recurso'").And.NotContain("MATRICULA");
    }

    [Fact(DisplayName = "A fase sem unidade é apontada pela posição na ordem do documento, e não pela ordem em que foi declarada")]
    public void Publicacao_FasesDeclaradasForaDeOrdem_ApontamAPosicaoNoDocumento()
    {
        ProcessoSeletivo processo = ProcessoComCronograma(
            new ModeloDeFase("RECURSO", 3) { ComUnidade = false, Nome = "Recurso" }.Criar(),
            new ModeloDeFase("RESULTADO", 1).Criar(),
            new ModeloDeFase("MATRICULA", 2) { ComUnidade = false, Nome = "Matrícula" }.Criar());

        IReadOnlyList<FieldError> causas = PonteiroNoDocumento.Converter(
            ConfiguracaoAptaACongelar.Conferir(processo.Id, processo.Declaracao(), CadastrosDeTeste.Para(processo)).Errors, OrigemNoDocumento.Identidade);

        causas.Where(static causa => causa.Error.Code == "ProcessoSeletivo.FaseSemUnidadeResponsavel").Select(static causa => (causa.Field, causa.Error.Message))
            .Should().SatisfyRespectively(
                static primeira => (primeira.Field, primeira.Message.Contains("'Matrícula'", StringComparison.Ordinal)).Should().Be(("/cronograma/fases/1/unidadeResponsavelCodigo", true)),
                static segunda => (segunda.Field, segunda.Message.Contains("'Recurso'", StringComparison.Ordinal)).Should().Be(("/cronograma/fases/2/unidadeResponsavelCodigo", true)));
        processo.Declaracao().Cronograma.CronogramaFases.Select(static fase => fase.Codigo).Should().Equal("RESULTADO", "MATRICULA", "RECURSO");
    }

    [Fact(DisplayName = "Duas fases com o mesmo código e origens diferentes são recusadas na gravação do cronograma")]
    public void Gravacao_MesmoCodigoComOrigensDiferentes_RecusaTipoFaseDuplicado()
    {
        ProcessoSeletivo processo = ProcessoComCronograma(FaseConforme());
        FaseCronograma[] fases = [new ModeloDeFase("INSCRICAO", 1).Criar(), new ModeloDeFase("INSCRICAO", 2).Criar()];

        Result resultado = processo.DefinirCronogramaFases(fases, [], new([]));

        resultado.Errors.Should().ContainSingle().Which.Error.Code.Should().Be("ProcessoSeletivo.TipoFaseDuplicado");
    }
}
