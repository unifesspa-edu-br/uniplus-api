namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Canonicalization;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Publicacao;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;
using Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Conferencias;
using Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.TestSupport;

public sealed class CoerenciaEntreBlocosRecusadaNoEnvelopeTests
{
    [Theory]
    [InlineData("MODALIDADE_CONVOCACAO", true, true)]
    [InlineData("DADO_AUSENTE", false, false)]
    [InlineData("FAIXA_ETARIA", true, false)]
    public void Conferir_TermoCitaDadoCalculado_RespeitaDadosCongeladosEDependencias(string codigo, bool congelado, bool aceito)
    {
        Result<EnvelopeReidratado> resultado = ConferirTermoComDadoCalculado(codigo, congelado);
        resultado.IsSuccess.Should().Be(aceito, resultado.Error?.Message);
        if (!aceito)
        {
            resultado.Error!.Message.Should().Be("'dadosDosFormularios': uma citação não corresponde aos dados conhecidos pelo formulário.");
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Reidratar_TermoCitaModalidadeDaConvocacaoCongelada_Aceita(bool retificacao)
    {
        EntradaCanonicalizacao entrada = ExemploDeConfiguracao.Entrada();
        entrada.Processo.DefinirTaxaInscricao(ConfiguracaoTaxaInscricao.Criar(false, null, null).Value!).IsSuccess.Should().BeTrue();
        TipoDeAtoCongelado ato = new("RESULTADO_CLASSIFICACAO", "Resultado da classificação", true, true, false);
        entrada = entrada with { DadosDeCatalogo = new(TiposDeAtoCongelados: new Dictionary<string, TipoDeAtoCongelado> { [ato.Codigo] = ato }) };
        SnapshotCanonico versaoPublicada = new SnapshotPublicacaoCanonicalizer().Canonicalizar(entrada);
        JsonObject documento = JsonNode.Parse(versaoPublicada.Bytes)!.AsObject();
        IncluirTermoEDadoCalculado(documento, entrada.Processo);
        VersaoConfiguracao versao = VersaoComTermo(documento, entrada, versaoPublicada, retificacao);
        Result<EnvelopeReidratado> lido = new EnvelopeCodec().Reidratar(versao);
        lido.IsSuccess.Should().BeTrue(lido.Error?.Message);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Reidratar_Versao0065ComPreenchimento_PreservaBloco(bool presente)
    {
        EntradaCanonicalizacao entrada = EntradaParaVersao0065();
        SnapshotCanonico versaoPublicada = new SnapshotPublicacaoCanonicalizer().Canonicalizar(entrada);
        JsonObject documento = JsonNode.Parse(versaoPublicada.Bytes)!.AsObject();
        IncluirTermoEDadoCalculado(documento, entrada.Processo);
        documento.Remove("ordemDeRemanejamento");
        documento["preenchimentoDasVagas"] = presente ? PreenchimentoPublicadoTests.Bloco() : null;
        Result<EnvelopeReidratado> lido = new EnvelopeCodec().Reidratar(VersaoComTermo(documento, entrada, versaoPublicada, false, "0.0.65"));
        lido.IsSuccess.Should().BeTrue(lido.Error?.Message);
        (lido.Value!.Configuracao.Vagas.Preenchimento is not null).Should().Be(presente);
        lido.Value.Configuracao.Vagas.Cascata.Should().BeNull();
    }

    [Theory]
    [InlineData("v2", "REMANEJAMENTO_NA_HORA")]
    [InlineData("v1", null)]
    public void Reidratar_PreenchimentoPublicado_PreservaRegras(string versao, string? codigo)
    {
        JsonObject bloco = PreenchimentoPublicadoTests.Bloco();
        bloco["regraDeOcupacao"]!["versao"] = versao;
        bloco["regraDoMomentoDoRemanejamento"] = codigo is null ? null : RegraDoMomento(codigo);
        Result<EnvelopeReidratado> lido = LerPreenchimentoPublicado(bloco);
        lido.IsSuccess.Should().BeTrue(lido.Error?.Message);
        JsonNode.DeepEquals(SerializacaoDoPreenchimentoDasVagas.Serializar(lido.Value!.Configuracao.Vagas.Preenchimento), bloco).Should().BeTrue();
    }

    [Fact]
    public void Reidratar_RegraDoMomentoDesconhecida_Recusa()
    {
        JsonObject bloco = PreenchimentoPublicadoTests.Bloco();
        bloco["regraDeOcupacao"]!["versao"] = "v2";
        bloco["regraDoMomentoDoRemanejamento"] = RegraDoMomento("DESCONHECIDA");
        Result<EnvelopeReidratado> lido = LerPreenchimentoPublicado(bloco);
        lido.IsSuccess.Should().BeFalse();
        lido.Error!.Code.Should().Be("EnvelopeCodec.RegraDesconhecida");
    }

    private static JsonObject RegraDoMomento(string codigo) => new()
    {
        ["codigo"] = codigo,
        ["versao"] = "v1",
        ["hash"] = new string('a', 64)
    };

    private static Result<EnvelopeReidratado> LerPreenchimentoPublicado(JsonObject bloco)
    {
        EntradaCanonicalizacao entrada = EntradaParaVersao0065();
        SnapshotCanonico versaoPublicada = new SnapshotPublicacaoCanonicalizer().Canonicalizar(entrada);
        JsonObject documento = JsonNode.Parse(versaoPublicada.Bytes)!.AsObject();
        IncluirTermoEDadoCalculado(documento, entrada.Processo);
        documento.Remove("ordemDeRemanejamento");
        documento["preenchimentoDasVagas"] = bloco.DeepClone();
        return new EnvelopeCodec().Reidratar(VersaoComTermo(documento, entrada, versaoPublicada, false, "0.0.65"));
    }

    private static EntradaCanonicalizacao EntradaParaVersao0065()
    {
        EntradaCanonicalizacao entrada = ExemploDeConfiguracao.Entrada();
        entrada.Processo.DefinirTaxaInscricao(ConfiguracaoTaxaInscricao.Criar(false, null, null).Value!).IsSuccess.Should().BeTrue();
        TipoDeAtoCongelado ato = new("RESULTADO_CLASSIFICACAO", "Resultado da classificação", true, true, false);
        return entrada with { DadosDeCatalogo = new(TiposDeAtoCongelados: new Dictionary<string, TipoDeAtoCongelado> { [ato.Codigo] = ato }) };
    }

    private static VersaoConfiguracao VersaoComTermo(JsonObject documento, EntradaCanonicalizacao entrada, SnapshotCanonico versaoPublicada, bool retificacao, string? schemaVersion = null)
    {
        Guid ato = Guid.NewGuid();
        if (schemaVersion == "0.0.65") ApoioDasBancasCitadasNoEnvelope.RetirarDeclaracoesDaVersao0068(documento);
        if (retificacao)
            documento["retificacao"] = new JsonObject { ["editalRetificadoId"] = ato, ["motivo"] = "Correção", ["ciclosNovos"] = new JsonArray() };
        byte[] bytes = PerfilCanonicoV1.Instancia.Serializar(documento);
        DocumentoCongelado congelado = new(bytes, schemaVersion ?? versaoPublicada.SchemaVersion, versaoPublicada.AlgoritmoHash, entrada.HashDocumento);
        VersaoConfiguracao primeira = VersaoConfiguracao.Abrir(entrada.Processo.Id, congelado, ato, "usuario-ficticio", DateTimeOffset.UnixEpoch);
        return retificacao ? VersaoConfiguracao.Suceder(primeira, congelado, Guid.NewGuid(), "usuario-ficticio", DateTimeOffset.UnixEpoch) : primeira;
    }

    private static void IncluirTermoEDadoCalculado(JsonObject documento, ProcessoSeletivo processo)
    {
        const string codigo = "MODALIDADE_CONVOCACAO";
        JsonObject termo = FormularioComTermosNoEnvelope.Termo("TERMO", 0, CitacaoDeDado(codigo));
        documento["formularios"] = new JsonArray(FormularioComTermosNoEnvelope.Formulario("HABILITACAO", termo));
        documento["dadosCalculados"] = new JsonArray(JsonNode.Parse("""{"codigo":"MODALIDADE_CONVOCACAO","nome":"Modalidade da convocação","descricao":"Modalidade","componenteExibicao":null,"tipo":"OPCAO","quantidadeDeValores":"VALOR_UNICO","classificacaoProtecao":"PESSOAL","hipoteseLegal":"CUMPRIMENTO_OBRIGACAO_LEGAL","finalidadeTratamento":"Seleção"}"""));
        LeitorEnvelope leitor = new();
        (IReadOnlyList<FormularioProcesso> formularios, IReadOnlyList<TermoExigidoFormulario> termos) = LeituraDosFormularios.LerFormularios(leitor, documento, FormulariosDoDocumentoDeTeste.SemFases);
        leitor.Falhou.Should().BeFalse();
        Result<GrafoDependenciaConjunta> grafo = GrafoDependenciaConjunta.Construir([], DerivacoesDaOferta.Efetivas([], processo.DistribuicaoVagas), [], formularios, termos);
        documento["dependenciasEntreItens"] = SerializacaoDosDados.SerializarGrafoDependencia(grafo.Value!);
    }

    private static Result<EnvelopeReidratado> ConferirTermoComDadoCalculado(string codigo, bool congelado)
    {
        JsonObject termo = FormularioComTermosNoEnvelope.Termo("TERMO", 0, CitacaoDeDado(codigo));
        JsonObject documento = FormularioComTermosNoEnvelope.Documento(FormularioComTermosNoEnvelope.Formulario("HABILITACAO", termo));
        LeitorEnvelope leitor = new();
        (IReadOnlyList<FormularioProcesso> formularios, IReadOnlyList<TermoExigidoFormulario> termos) = LeituraDosFormularios.LerFormularios(leitor, documento, FormulariosDoDocumentoDeTeste.SemFases);
        PrepararTestemunhos(documento, [], formularios, termos);
        BlocosDoEnvelope blocos = Blocos([], new(StringComparer.Ordinal), formularios);
        Dictionary<string, DadoDerivadoCongelado> calculados = congelado ? new() { [codigo] = DadoCalculado(codigo) } : new();
        blocos = blocos with { Configuracao = Configuracao() with { Dados = ExemploDeConfiguracao.Entrada().Dados }, Documentos = blocos.Documentos with { TermosExigidos = termos }, Coleta = blocos.Coleta with { DadosDerivadosCongelados = calculados }, Publicacao = Publicacao() };
        VersaoConfiguracao versao = VersaoConfiguracao.Abrir(Guid.NewGuid(), Congelado(blocos.Configuracao.HashDocumento), Guid.NewGuid(), "usuario-ficticio", DateTimeOffset.UnixEpoch);
        return CoerenciaEntreBlocos.Conferir(blocos, versao, documento);
    }

    private static DadoDerivadoCongelado DadoCalculado(string codigo) =>
        new(codigo, "Dado calculado", "Descrição", null, TipoDoDado.Opcao, QuantidadeDeValores.ValorUnico,
            "PESSOAL", "CUMPRIMENTO_OBRIGACAO_LEGAL", "Seleção");

    [Fact]
    public void Conferir_ItemForaDaEstruturaDoFormulario_NaoRepeteValor()
    {
        const string valor = "EXEMPLO_DADO_FORA_DA_SECAO";
        JsonObject documento = Documento(valor);
        (IReadOnlyList<FormularioProcesso> formularios, FormulariosDoDocumento doDocumento, LeitorEnvelope leitor) = LerFormularios(documento);
        (IReadOnlyList<DadoColetado> dados, Dictionary<string, IReadOnlyList<ValorDominioDeclaradoCongelado>?> valores) = LeituraDosDados.LerDadosColetados(leitor, documento, doDocumento);
        leitor.Falhou.Should().BeFalse();
        documento.ToJsonString().Should().Contain(valor);
        Result<EnvelopeReidratado> resultado = CoerenciaEntreBlocos.Conferir(Blocos(dados, valores, formularios), null!, documento);
        ConferirErroSemExporValor(resultado, valor, "itens não correspondem à estrutura");
    }

    [Fact]
    public void Ler_ItemDeFormularioQueOEnvelopeNaoTraz_RecusaSemRepetirOCodigo()
    {
        const string valor = "INSCRICAO";
        JsonObject documento = FormularioComTermosNoEnvelope.Documento();
        documento["dadosDosFormularios"] = new JsonArray(ConferenciaDoVocabularioRecusadaNoEnvelopeTests.Dado("EXEMPLO_DADO", 0));
        (_, FormulariosDoDocumento doDocumento, LeitorEnvelope leitor) = LerFormularios(documento);

        LeituraDosDados.LerDadosColetados(leitor, documento, doDocumento);

        FieldError causa = leitor.Falha<object>().Errors.Should().ContainSingle().Subject;
        causa.Error.Code.Should().Be("EnvelopeCodec.EnvelopeMalformado");
        causa.Error.Message.Should().Be("'dadosDosFormularios[0].formularioCodigo' não é o código de um formulário do documento.").And.NotContainEquivalentOf(valor);
        causa.Field.Should().Be("dadosDosFormularios[0].formularioCodigo");
    }

    [Fact]
    public void Conferir_CitacaoInvalida_NaoRepeteValor()
    {
        const string valor = "EXEMPLO_CITACAO_AUSENTE";
        JsonObject formulario = FormularioComTermosNoEnvelope.Formulario("INSCRICAO");
        JsonArray exibicao = CitacaoDeDado(valor);
        formulario["paginas"]!.AsArray().Insert(0, FormularioComTermosNoEnvelope.Pagina("PAGINA", 0, "SECAO", null, exibicao));
        formulario["paginas"]![1]!["ordem"] = 1;
        JsonObject documento = FormularioComTermosNoEnvelope.Documento(formulario);
        documento["dadosDosFormularios"] = new JsonArray();
        ConferirRecusa(documento, valor, "uma citação não corresponde aos dados conhecidos pelo formulário");
    }

    [Fact]
    public void Conferir_EdicaoDoEnemSemClassificacaoEnem_NaoRepeteValor()
    {
        const string valor = "ROTULO_FICTICIO_EDICAO";
        JsonObject formulario = FormularioComTermosNoEnvelope.Formulario("INSCRICAO");
        formulario["paginas"]!.AsArray().Insert(0, FormularioComTermosNoEnvelope.Pagina("PAGINA", 0, "SECAO", null));
        formulario["paginas"]![1]!["ordem"] = 1;
        JsonObject dado = ConferenciaDoVocabularioRecusadaNoEnvelopeTests.Dado("EDICOES_DO_ENEM", 0);
        dado["rotulo"] = valor;
        JsonObject documento = FormularioComTermosNoEnvelope.Documento(formulario);
        documento["dadosDosFormularios"] = new JsonArray(dado);
        ConferirRecusa(documento, valor, "a edição do ENEM exige classificação pelo ENEM");
    }

    [Fact]
    public void Conferir_TermoCitaResumoCongelado_LeSemErro()
    {
        JsonObject formulario = FormularioComTermosNoEnvelope.Formulario("INSCRICAO", FormularioComTermosNoEnvelope.Termo("TERMO", 0, CitacaoDeDado("TOTAL")));
        formulario["paginas"]!.AsArray().Insert(0, FormularioComTermosNoEnvelope.Pagina("DADOS", 0, "SECAO", null));
        formulario["paginas"]![1]!["ordem"] = 1;
        JsonObject documento = FormularioComTermosNoEnvelope.Documento(formulario);
        LeitorEnvelope leitor = new();
        (IReadOnlyList<FormularioProcesso> formularios, IReadOnlyList<TermoExigidoFormulario> termos) = LeituraDosFormularios.LerFormularios(leitor, documento, FormulariosDoDocumentoDeTeste.SemFases);
        GrupoColetado grupo = ItensDoFormularioDeTeste.Grupo("FAMILIA", 0, formularios[0], "DADOS");
        DefinicaoAgregado agregado = new("TOTAL", "FAMILIA", "FAMILIA_DADO", OperacaoAgregado.Existe);
        ConferirResumoCongelado(documento, leitor, formularios, termos, grupo, agregado);
    }

    private static void ConferirResumoCongelado(JsonObject documento, LeitorEnvelope leitor, IReadOnlyList<FormularioProcesso> formularios,
        IReadOnlyList<TermoExigidoFormulario> termos, GrupoColetado grupo, DefinicaoAgregado agregado)
    {
        documento["gruposDosFormularios"] = SerializacaoDosDados.SerializarGruposColetados([grupo], formularios, null, [agregado]);
        List<DefinicaoAgregado> agregados = [];
        IReadOnlyList<GrupoColetado> grupos = LeituraDosGrupos.LerGruposColetados(leitor, documento, new(StringComparer.Ordinal), agregados, FormulariosDoDocumentoDeTeste.De(formularios));
        leitor.Falhou.Should().BeFalse();
        PrepararTestemunhosDoGrupo(documento, formularios, termos, grupos);
        BlocosDoEnvelope blocos = Blocos([], new(StringComparer.Ordinal), formularios);
        blocos = blocos with { Configuracao = Configuracao() with { Dados = ExemploDeConfiguracao.Entrada().Dados }, Documentos = blocos.Documentos with { TermosExigidos = termos }, Coleta = blocos.Coleta with { GruposColetados = grupos, AgregadosDosGrupos = agregados }, Publicacao = Publicacao() };
        VersaoConfiguracao versao = VersaoConfiguracao.Abrir(Guid.NewGuid(), Congelado(blocos.Configuracao.HashDocumento), Guid.NewGuid(), "usuario-ficticio", DateTimeOffset.UnixEpoch);
        CoerenciaEntreBlocos.Conferir(blocos, versao, documento).IsSuccess.Should().BeTrue();
    }

    private static void PrepararTestemunhosDoGrupo(JsonObject documento, IReadOnlyList<FormularioProcesso> formularios,
        IReadOnlyList<TermoExigidoFormulario> termos, IReadOnlyList<GrupoColetado> grupos)
    {
        Result<GrafoDependenciaConjunta> grafo = GrafoDependenciaConjunta.Construir([], [], [], formularios, termos, grupos);
        grafo.IsSuccess.Should().BeTrue();
        documento["dependenciasEntreItens"] = SerializacaoDosDados.SerializarGrafoDependencia(grafo.Value!);
        documento["modalidadesOfertadas"] = SerializacaoDosDados.SerializarModalidadesOfertadas([]);
        documento["cronogramaFases"] = new JsonObject { ["origemCandidatos"] = "INSCRICAO_PROPRIA", ["fases"] = new JsonArray() };
    }

    private static BlocosDaPublicacao Publicacao() => new()
    {
        Divulgacao = null,
        RegraDoNomeAbreviado = null,
        TaxaInscricao = null,
        Localidade = null,
        FusoHorario = "UTC",
        OpcoesDeCurso = null!,
        AlgoritmoContagemPrazo = null,
        CalendarioDiasUteis = null,
        IdentificadorLegivel = null,
    };

    private static void ConferirRecusa(JsonObject documento, string valor, string mensagem)
    {
        documento.ToJsonString().Should().Contain(valor);
        LeitorEnvelope leitor = new();
        (IReadOnlyList<FormularioProcesso> formularios, IReadOnlyList<TermoExigidoFormulario> termos) = LeituraDosFormularios.LerFormularios(leitor, documento, FormulariosDoDocumentoDeTeste.SemFases);
        (IReadOnlyList<DadoColetado> dados, Dictionary<string, IReadOnlyList<ValorDominioDeclaradoCongelado>?> valores) = LeituraDosDados.LerDadosColetados(leitor, documento, FormulariosDoDocumentoDeTeste.De(formularios));
        leitor.Falhou.Should().BeFalse();
        PrepararTestemunhos(documento, dados, formularios, termos);
        BlocosDoEnvelope blocos = Blocos(dados, valores, formularios) with { Configuracao = Configuracao() };
        VersaoConfiguracao versao = VersaoConfiguracao.Abrir(Guid.NewGuid(), Congelado(blocos.Configuracao.HashDocumento), Guid.NewGuid(), "usuario-ficticio", DateTimeOffset.UnixEpoch);
        Result<EnvelopeReidratado> resultado = CoerenciaEntreBlocos.Conferir(blocos, versao, documento);
        ConferirErroSemExporValor(resultado, valor, mensagem);
    }

    private static JsonArray CitacaoDeDado(string codigoDoDado) => new(new JsonArray(new JsonObject
    {
        ["codigoDoDado"] = codigoDoDado,
        ["operador"] = "IGUAL",
        ["valor"] = true,
    }));

    private static void ConferirErroSemExporValor(Result<EnvelopeReidratado> resultado, string valor, string mensagem)
    {
        FieldError causa = resultado.Errors.Should().ContainSingle().Subject;
        causa.Error.Code.Should().Be("EnvelopeCodec.EnvelopeMalformado");
        causa.Error.Message.Should().Contain(mensagem).And.NotContainEquivalentOf(valor);
        causa.Field.Should().BeNull();
    }

    private static DocumentoCongelado Congelado(string hashDocumento)
    {
        SnapshotCanonico versaoPublicada = new SnapshotPublicacaoCanonicalizer().Canonicalizar(ExemploDeConfiguracao.Entrada());
        return new(versaoPublicada.Bytes, versaoPublicada.SchemaVersion, versaoPublicada.AlgoritmoHash, hashDocumento);
    }

    private static void PrepararTestemunhos(JsonObject documento, IReadOnlyList<DadoColetado> dados,
        IReadOnlyList<FormularioProcesso> formularios, IReadOnlyList<TermoExigidoFormulario> termos)
    {
        Result<GrafoDependenciaConjunta> grafo = GrafoDependenciaConjunta.Construir(dados, [], [], formularios, termos);
        grafo.IsSuccess.Should().BeTrue();
        documento["dependenciasEntreItens"] = SerializacaoDosDados.SerializarGrafoDependencia(grafo.Value!);
        documento["modalidadesOfertadas"] = SerializacaoDosDados.SerializarModalidadesOfertadas([]);
        documento["cronogramaFases"] = new JsonObject { ["origemCandidatos"] = "INSCRICAO_PROPRIA", ["fases"] = new JsonArray() };
    }

    private static BlocosDaConfiguracao Configuracao() => new()
    {
        Dados = null,
        HashDocumento = new string('a', 64),
        MotivosDeDecisao = [],
        Etapas = [],
        Distribuicao = [],
        Atendimento = null,
        Fada = null,
        Cascata = null,
        Desempate = [],
        Classificacao = null,
        CronogramaFases = [],
    };

    private static JsonObject Documento(string codigoDoDado)
    {
        JsonObject documento = FormularioComTermosNoEnvelope.Documento(FormularioComTermosNoEnvelope.Formulario("INSCRICAO"));
        documento["dadosDosFormularios"] = new JsonArray(ConferenciaDoVocabularioRecusadaNoEnvelopeTests.Dado(codigoDoDado, 0));
        return documento;
    }

    private static (IReadOnlyList<FormularioProcesso> Formularios, FormulariosDoDocumento DoDocumento, LeitorEnvelope Leitor) LerFormularios(JsonObject documento)
    {
        LeitorEnvelope leitor = new();
        (IReadOnlyList<FormularioProcesso> formularios, _) = LeituraDosFormularios.LerFormularios(leitor, documento, FormulariosDoDocumentoDeTeste.SemFases);
        return (formularios, FormulariosDoDocumentoDeTeste.De(formularios), leitor);
    }

    private static BlocosDoEnvelope Blocos(IReadOnlyList<DadoColetado> dados,
        Dictionary<string, IReadOnlyList<Unifesspa.UniPlus.Selecao.Application.Abstractions.ValorDominioDeclaradoCongelado>?> valores,
        IReadOnlyList<FormularioProcesso> formularios) => new(null!, Documentos(formularios), null!, null, [], Coleta(dados, valores));

    private static BlocosDosDocumentos Documentos(IReadOnlyList<FormularioProcesso> formularios) => new()
    {
        Conformidade = null,
        DocumentosExigidos = [],
        ReferenciaTemporalDados = null,
        MetadadosDadosCongelados = null,
        Formularios = formularios,
        TermosExigidos = [],
    };

    private static BlocosDeColeta Coleta(IReadOnlyList<DadoColetado> dados,
        Dictionary<string, IReadOnlyList<Unifesspa.UniPlus.Selecao.Application.Abstractions.ValorDominioDeclaradoCongelado>?> valores) => new()
        {
            DadosColetados = dados,
            ValoresSelecionaveis = valores,
            GruposColetados = [],
            AgregadosDosGrupos = [],
            RegrasDerivacao = [],
            VersaoInterpretador = CalculoDosDadosDerivados.VersaoSemantica,
            ApresentacaoDosPressupostos = new Dictionary<string, Unifesspa.UniPlus.Regras.Formularios.ApresentacaoDoDado>(),
            TiposDeAtoCongelados = new Dictionary<string, Unifesspa.UniPlus.Selecao.Application.Abstractions.TipoDeAtoCongelado>(),
            DadosDerivadosCongelados = new Dictionary<string, Unifesspa.UniPlus.Selecao.Application.Abstractions.DadoDerivadoCongelado>(),
        };
}
