namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Recursos;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Conformidade;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using Xunit;

public sealed class FormulariosDosRecursosTests
{
    [Fact]
    public void Causas_RecursoSemFormulario_RecusaNoCampo() =>
        Codigos(ApoioDosFormulariosDosRecursos.Configuracao(null, null, false)).Should().Equal(FormularioDoRecursoErrorCodes.NaoDeclarado);

    [Fact]
    public void Causas_FormularioInexistente_RecusaApenasInexistencia() =>
        Codigos(ApoioDosFormulariosDosRecursos.Configuracao("RECURSO", null, false)).Should().Equal(FormularioDoRecursoErrorCodes.Inexistente);

    [Fact]
    public void Causas_FormularioDaMesmaFaseNaoObrigatorio_Aceita() =>
        Codigos(ApoioDosFormulariosDosRecursos.Configuracao("RECURSO", true, false)).Should().BeEmpty();

    [Fact]
    public void Causas_FormularioDeOutraFaseEObrigatorio_AcumulaNaOrdem() =>
        Codigos(ApoioDosFormulariosDosRecursos.Configuracao("RECURSO", false, true)).Should().Equal(
            FormularioDoRecursoErrorCodes.DeOutraFase, FormularioDoRecursoErrorCodes.Obrigatorio);

    [Fact]
    public void Causas_FormularioSemFase_NaoJulgaFase() =>
        Codigos(ApoioDosFormulariosDosRecursos.Configuracao("RECURSO", null, true, criarFormulario: true)).Should().Equal(FormularioDoRecursoErrorCodes.Obrigatorio);

    [Fact]
    public void Causas_FormularioSemCodigo_NaoAfirmaInexistencia()
    {
        ConfiguracaoDeclarada configuracao = ApoioDosFormulariosDosRecursos.Configuracao("RECURSO", null, false);
        Codigos(ComParteRecusada(configuracao, "formularios")).Should().BeEmpty();
    }

    [Fact]
    public void Causas_FormularioRecusadoDeOutroCodigo_AfirmaAInexistenciaDoFormularioCitado()
    {
        ConfiguracaoDeclarada configuracao = ApoioDosFormulariosDosRecursos.Configuracao("FORMULARIO_NUNCA_ENVIADO", null, false);
        Codigos(ComFormularioRecusado(configuracao, "FORMULARIO_A", TituloRecusado)).Should().Equal(FormularioDoRecursoErrorCodes.Inexistente);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    public void Causas_FormularioRecusadoSemCodigo_NaoAfirmaInexistenciaDoFormularioCitado(string? codigoRecusado)
    {
        ConfiguracaoDeclarada configuracao = ApoioDosFormulariosDosRecursos.Configuracao("FORMULARIO_NUNCA_ENVIADO", null, false);
        Codigos(ComFormularioRecusado(configuracao, codigoRecusado, TituloRecusado)).Should().BeEmpty();
    }

    [Fact]
    public void Causas_FormularioRecusadoCitadoPeloRecurso_NaoAfirmaInexistencia()
    {
        ConfiguracaoDeclarada configuracao = ApoioDosFormulariosDosRecursos.Configuracao("FORMULARIO_A", null, false);
        Codigos(ComFormularioRecusado(configuracao, "FORMULARIO_A", TituloRecusado)).Should().BeEmpty();
    }

    [Fact]
    public void Causas_FormularioRecusadoComCodigoForaDoFormato_AfirmaAInexistenciaDoFormularioCitado()
    {
        ConfiguracaoDeclarada configuracao = ApoioDosFormulariosDosRecursos.Configuracao("FORMULARIO_NUNCA_ENVIADO", null, false);
        Codigos(ComFormularioRecusado(configuracao, "recurso-1", CodigoForaDoFormato)).Should().Equal(FormularioDoRecursoErrorCodes.Inexistente);
    }

    [Fact]
    public void Causas_RecursoCitaFormularioDeFaseRecusada_NaoAfirmaInexistencia()
    {
        ConfiguracaoDeclarada configuracao = ApoioDosFormulariosDosRecursos.Configuracao("RECURSO", null, false);
        Codigos(ComFaseRecusada(configuracao, "RECURSO")).Should().BeEmpty();
    }

    [Fact]
    public void Causas_RecursoCitaFormularioNuncaEnviado_ComFaseRecusada_SoiAInexistencia()
    {
        ConfiguracaoDeclarada configuracao = ApoioDosFormulariosDosRecursos.Configuracao("FORMULARIO_NUNCA_ENVIADO", null, false);
        Codigos(ComFaseRecusada(configuracao)).Should().Equal(FormularioDoRecursoErrorCodes.Inexistente);
    }

    [Fact]
    public void Causas_RegraDaFaseRecusada_NaoJulgaFormulario()
    {
        ConfiguracaoDeclarada configuracao = ApoioDosFormulariosDosRecursos.Configuracao(null, null, false);
        Codigos(ComParteRecusada(configuracao, "fases[0].regraRecurso")).Should().BeEmpty();
    }

    [Fact]
    public void Causas_RecursoRetiradoPelaLeitura_NaoJulgaFormulario()
    {
        ConfiguracaoDeclarada configuracao = ApoioDosFormulariosDosRecursos.ComEtapa(null, null, false);
        configuracao.Avaliacao.Etapas[0].DefinirRecursos([]).IsSuccess.Should().BeTrue();
        Codigos(ComParteRecusada(configuracao, "etapas[0].recursos")).Should().BeEmpty();
    }

    [Fact]
    public void Causas_FaseDaEtapaAmbigua_NaoJulgaOutraFase()
    {
        ConfiguracaoDeclarada configuracao = ApoioDosFormulariosDosRecursos.ComEtapa("RECURSO", false, true);
        FaseCronograma duplicada = new ModeloDeFase(configuracao.Avaliacao.Etapas[0].FaseCodigo!, 3).Criar();
        CronogramaDeclarado original = configuracao.Cronograma;
        CronogramaDeclarado cronograma = new(original.Localidade, original.AlgoritmoContagemPrazo, [.. original.CronogramaFases, duplicada]);
        ConfiguracaoDeclarada ambigua = new(configuracao.Identidade, cronograma, configuracao.Avaliacao, configuracao.Vagas,
            configuracao.Exigencias, configuracao.Coleta, configuracao.DivulgacaoETaxa);
        Codigos(ambigua).Should().Equal(FormularioDoRecursoErrorCodes.Obrigatorio);
    }

    [Theory]
    [InlineData(null, null, false, FormularioDoRecursoErrorCodes.NaoDeclarado)]
    [InlineData("RECURSO", null, false, FormularioDoRecursoErrorCodes.Inexistente)]
    [InlineData("RECURSO", true, true, FormularioDoRecursoErrorCodes.Obrigatorio)]
    public void Causas_RecursoDaEtapa_RecusaNoCampo(string? codigo, bool? mesmaFase, bool obrigatorio, string esperado)
    {
        ConfiguracaoDeclarada configuracao = ApoioDosFormulariosDosRecursos.ComEtapa(codigo, mesmaFase, obrigatorio);
        FieldError causa = FormulariosDosRecursos.Causas(configuracao, CronogramaDoProcesso.Do(configuracao.Cronograma.CronogramaFases)).Single();
        causa.Field.Should().Be("etapas[0].recursos[0].formularioCodigo");
        causa.Error.Code.Should().Be(esperado);
    }

    [Fact]
    public void Causas_EtapaDeOutraFaseEObrigatorio_Acumula() =>
        Codigos(ApoioDosFormulariosDosRecursos.ComEtapa("RECURSO", false, true)).Should().Equal(
            FormularioDoRecursoErrorCodes.DeOutraFase, FormularioDoRecursoErrorCodes.Obrigatorio);

    [Theory]
    [InlineData(null, null, false)]
    [InlineData("RECURSO", true, true)]
    [InlineData("RECURSO", true, false)]
    public void Painel_ConformeSomenteComFormularioAdequado(string? codigo, bool? mesmaFase, bool esperado)
    {
        ConfiguracaoDeclarada configuracao = ApoioDosFormulariosDosRecursos.Configuracao(codigo, mesmaFase, mesmaFase is true && !esperado);
        ChecklistDeConformidade.AvaliarConformidade(configuracao, CadastrosDeTeste.Padrao)
            .Single(static item => item.Codigo == "cronograma_formulario_do_recurso").Ok.Should().Be(esperado);
    }

    [Fact]
    public void Painel_FormularioSemCodigo_FicaPendente()
    {
        ConfiguracaoDeclarada configuracao = ApoioDosFormulariosDosRecursos.Configuracao("RECURSO", null, false);
        ChecklistDeConformidade.AvaliarConformidade(ComParteRecusada(configuracao, "formularios"), CadastrosDeTeste.Padrao)
            .Single(static item => item.Codigo == "cronograma_formulario_do_recurso").Ok.Should().BeFalse();
    }

    [Fact]
    public void Painel_FormularioDeFaseRecusadaDoRecurso_FicaPendente()
    {
        ConfiguracaoDeclarada configuracao = ApoioDosFormulariosDosRecursos.Configuracao("RECURSO", null, false);
        ChecklistDeConformidade.AvaliarConformidade(ComFaseRecusada(configuracao, "RECURSO"), CadastrosDeTeste.Padrao)
            .Single(static item => item.Codigo == "cronograma_formulario_do_recurso").Ok.Should().BeFalse();
    }

    [Fact]
    public void Painel_FormularioRecusadoDeOutroCodigo_ComFormularioAdequado_FicaCumprido()
    {
        ConfiguracaoDeclarada configuracao = ApoioDosFormulariosDosRecursos.Configuracao("FORMULARIO_C", true, false);
        ChecklistDeConformidade.AvaliarConformidade(ComFormularioRecusado(configuracao, "FORMULARIO_A", TituloRecusado), CadastrosDeTeste.Padrao)
            .Single(static item => item.Codigo == "cronograma_formulario_do_recurso").Ok.Should().BeTrue();
    }

    [Fact]
    public void Painel_CodigoNaoAdotadoSemFaseRecusada_FicaPendente()
    {
        ConfiguracaoDeclarada configuracao = ApoioDosFormulariosDosRecursos.Configuracao("RECURSO", null, false);
        ChecklistDeConformidade.AvaliarConformidade(ComSoCodigoNaoAdotado(configuracao, "RECURSO"), CadastrosDeTeste.Padrao)
            .Single(static item => item.Codigo == "cronograma_formulario_do_recurso").Ok.Should().BeFalse();
    }

    [Fact]
    public void Codigos_RecursoDaFaseEDaEtapa_SemCitarORecursoSemFormulario()
    {
        FaseCronograma[] fases =
        [
            ApoioDosFormulariosDosRecursos.FaseComRecurso("RECURSO_DA_FASE", "SEM_EFEITO_SUSPENSIVO"),
            ApoioDosFormulariosDosRecursos.FaseComRecurso(null, "SEM_EFEITO_SUSPENSIVO"),
            new ModeloDeFase("OUTRA", 2).Criar(),
        ];
        EtapaProcesso[] etapas = [EtapaComRecurso("RECURSO_DA_ETAPA"), EtapaComRecurso(null)];

        FormulariosDosRecursos.Codigos(fases, etapas).Select(static codigo => codigo.Valor)
            .Should().BeEquivalentTo("RECURSO_DA_FASE", "RECURSO_DA_ETAPA");
    }

    private static EtapaProcesso EtapaComRecurso(string? formulario) =>
        ApoioDosFormulariosDosRecursos.ComEtapa(formulario, null, false).Avaliacao.Etapas[0];

    private static ConfiguracaoDeclarada ComParteRecusada(ConfiguracaoDeclarada configuracao, string caminho)
    {
        FieldError erro = new(caminho, new DomainError("erro", "Recusado."));
        OrigemNoDocumento origem = OrigemNoDocumento.SoComPartesRecusadas([new ParteRecusada(caminho, null, 0, erro)]);
        return configuracao.ComOrigemDoDocumento(origem);
    }

    // A leitura recusa o formulário e guarda a causa na lista dos formulários, com o código como veio; o código com texto vai para as não adotadas.
    private static ConfiguracaoDeclarada ComFormularioRecusado(ConfiguracaoDeclarada configuracao, string? codigoRecusado, FieldError recusa) =>
        configuracao.ComOrigemDoDocumento(OrigemNoDocumento.Reunir(
        [
            OrigemNoDocumento.SoComPartesRecusadas([new ParteRecusada("formularios", codigoRecusado, 0, recusa)]),
            OrigemNoDocumento.DasPartesNaoAdotadas([], string.IsNullOrWhiteSpace(codigoRecusado) ? [] : [codigoRecusado], []),
        ]));

    private static readonly FieldError TituloRecusado = new("/formularios/0/titulo",
        new DomainError(EstruturaFormularioErrorCodes.TituloTamanho, "O título do formulário excede o tamanho máximo."));

    private static readonly FieldError CodigoForaDoFormato = new("/formularios/0/codigo",
        new DomainError(CodigoDoFormularioErrorCodes.FormatoInvalido, "O código do formulário está fora do formato."));

    private static readonly ParteRecusada FaseRecusadaNoDocumento = new("fases", "resultado", 1,
        new FieldError("/cronograma/fases/1/tipoFaseCodigo",
            new DomainError(FaseCronogramaErrorCodes.TipoFaseNaoEncontrado, "O tipo de fase citado pela fase não existe no catálogo ou foi removido.")));

    private static ConfiguracaoDeclarada ComFaseRecusada(ConfiguracaoDeclarada configuracao, params string[] formulariosNaoAdotados) =>
        configuracao.ComOrigemDoDocumento(OrigemNoDocumento.Reunir(
        [
            OrigemNoDocumento.SoComPartesRecusadas([FaseRecusadaNoDocumento]),
            OrigemNoDocumento.DasPartesNaoAdotadas([], formulariosNaoAdotados, []),
        ]));

    // A origem só com o código não adotado, sem recusa nem fase recusada: o que deixa o item pendente é a citação não conferida.
    private static ConfiguracaoDeclarada ComSoCodigoNaoAdotado(ConfiguracaoDeclarada configuracao, string codigo) =>
        configuracao.ComOrigemDoDocumento(OrigemNoDocumento.DasPartesNaoAdotadas([], [codigo], []));

    private static string[] Codigos(ConfiguracaoDeclarada configuracao) =>
        [.. FormulariosDosRecursos.Causas(configuracao, CronogramaDoProcesso.Do(configuracao.Cronograma.CronogramaFases, configuracao.Origem))
            .Select(static causa => causa.Error.Code)];
}

internal static class ApoioDosFormulariosDosRecursos
{
    internal static ConfiguracaoDeclarada Configuracao(
        string? codigo, bool? mesmaFase, bool obrigatorio, bool criarFormulario = false, string efeitoSuspensivo = "SEM_EFEITO_SUSPENSIVO")
    {
        FaseCronograma fase = FaseComRecurso(codigo, efeitoSuspensivo);
        ProcessoSeletivo processo = ProcessoConformeFactory.Criar(fase: fase);
        FaseCronograma outra = new ModeloDeFase("OUTRA", 2).Criar();
        ConfiguracaoDeclarada declaracao = ComOutraFase(processo.Declaracao(), outra);
        CronogramaDoProcesso cronograma = CronogramaDoProcesso.Do([fase, outra]);
        return ComFormulario(declaracao, cronograma, codigo, mesmaFase, obrigatorio, criarFormulario);
    }

    internal static FaseCronograma FaseComRecurso(string? formularioCodigo, string efeitoSuspensivo)
    {
        RegraRecursoFase regra = RegraRecursoFase.Criar(
            ReferenciaRegra.De(RegraDePrazoDoRecurso.ContadoDaPublicacaoDoAto.Codigo(), "v1", new string('a', 64)),
            ParametrosDoRecursoDeTeste.Declarados(48m, UnidadePrazo.Horas, efeitoSuspensivo: efeitoSuspensivo) with { FormularioCodigo = formularioCodigo },
            ProcessoConformeFactory.ProdutoPreliminarId).Value!;
        return ProcessoConformeFactory.FaseConforme(regra);
    }

    internal static ConfiguracaoDeclarada ComEtapa(string? codigo, bool? mesmaFase, bool obrigatorio, string efeitoSuspensivo = "SEM_EFEITO_SUSPENSIVO")
    {
        ConfiguracaoDeclarada configuracao = Configuracao(codigo, mesmaFase, obrigatorio);
        EtapaProcesso etapa = PendenciasDosProcedimentosDeRecursoTests.EtapaComJanela(ProcedimentosDeRecurso.Nenhum);
        RecursoDaEtapa original = etapa.Recursos.Single();
        RecursoDaEtapa recurso = RecursoDaEtapa.Criar(original.Regra,
            ParametrosDoRecursoDeTeste.Declarados(48m, UnidadePrazo.Horas, efeitoSuspensivo: efeitoSuspensivo) with { FormularioCodigo = codigo }, original.ProdutoAncoraId).Value!;
        etapa.DefinirRecursos([recurso]).IsSuccess.Should().BeTrue();
        ProcessoSeletivo processo = ProcessoConformeFactory.Criar();
        processo.DefinirEtapas([etapa], new([])).IsSuccess.Should().BeTrue();
        return new(configuracao.Identidade, SemRecursoDaFase(configuracao), processo.Declaracao().Avaliacao,
            configuracao.Vagas, configuracao.Exigencias, configuracao.Coleta, configuracao.DivulgacaoETaxa);
    }

    private static CronogramaDeclarado SemRecursoDaFase(ConfiguracaoDeclarada configuracao)
    {
        CronogramaDeclarado cronograma = configuracao.Cronograma;
        FaseCronograma fase = cronograma.CronogramaFases[0];
        fase.AtualizarDe(ProcessoConformeFactory.FaseConforme(), []);
        return new(cronograma.Localidade, cronograma.AlgoritmoContagemPrazo, [fase, cronograma.CronogramaFases[1]]);
    }

    private static ConfiguracaoDeclarada ComOutraFase(ConfiguracaoDeclarada declaracao, FaseCronograma outra)
    {
        CronogramaDeclarado atual = declaracao.Cronograma;
        CronogramaDeclarado cronograma = new(atual.Localidade, atual.AlgoritmoContagemPrazo, [.. atual.CronogramaFases, outra]);
        return new(declaracao.Identidade, cronograma, declaracao.Avaliacao, declaracao.Vagas, declaracao.Exigencias, declaracao.Coleta, declaracao.DivulgacaoETaxa);
    }

    private static ConfiguracaoDeclarada ComFormulario(
        ConfiguracaoDeclarada declaracao, CronogramaDoProcesso cronograma, string? codigo, bool? mesmaFase, bool obrigatorio, bool criarFormulario)
    {
        if (codigo is null || (mesmaFase is null && !criarFormulario))
        {
            return declaracao;
        }

        Guid? faseId = mesmaFase is null ? null : cronograma.Fases[mesmaFase.Value ? 0 : 1].Id;
        FormularioDeclarado declarado = new(CodigoDoFormulario.Criar(codigo).Value!, faseId, obrigatorio);
        FormularioProcesso formulario = FormularioProcesso.Criar(declarado, cronograma, null, FormularioDeTeste.Paginas()).Value!;
        ColetaDeclarada coleta = declaracao.Coleta;
        ColetaDeclarada nova = new(coleta.Campos, coleta.GruposColetados, [.. coleta.Formularios, formulario], coleta.TermosExigidos,
            coleta.OpcoesDeclaradas, coleta.RegrasDerivacao, coleta.ReferenciaTemporalDados);
        return new(declaracao.Identidade, declaracao.Cronograma, declaracao.Avaliacao, declaracao.Vagas, declaracao.Exigencias, nova, declaracao.DivulgacaoETaxa);
    }
}
