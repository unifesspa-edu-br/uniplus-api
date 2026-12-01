namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Opcoes;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ConferenciaDaConfiguracao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Conformidade;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Opcoes;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Publicacao;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class ConferenciaDasOpcoesAoCongelarTests
{
    private const string Dado = "DADO_DE_TESTE";
    private static OpcaoDoDado Opcao(string dado, string codigo, int ordem) => OpcaoDoDado.Criar(dado, codigo, codigo, ordem).Value!;

    private static ConfiguracaoDeclarada Configuracao(ProcessoSeletivo processo, params OpcoesDoDado[] opcoes)
    {
        ConfiguracaoDeclarada original = processo.Declaracao();
        ColetaDeclarada coleta = original.Coleta;
        return new(original.Identidade, original.Cronograma, original.Avaliacao, original.Vagas, original.Exigencias,
            ColetaDeclarada.ComOpcoesDosDados(opcoes, coleta.Campos, coleta.GruposColetados, coleta.Formularios,
                coleta.TermosExigidos, coleta.RegrasDerivacao, coleta.ReferenciaTemporalDados), original.DivulgacaoETaxa);
    }

    private static CadastrosDaConfiguracao Cadastros(ProcessoSeletivo processo)
    {
        CadastrosDaConfiguracao c = CadastrosDeTeste.Para(processo);
        return new(c.ContagemDePrazos, c.DadosDeModalidade, c.TiposDeAtoUnicos, c.Corretores, c.Protecao, c.MotivosEscolhidos, c.Historico)
        {
            CatalogoDosDados = c.CatalogoDosDados,
            MunicipiosDoGeo = c.MunicipiosDoGeo,
            Precedencias = c.Precedencias,
            Regras = c.Regras,
            NomesDasFases = c.NomesDasFases,
            DadosParaOpcoes = new Dictionary<string, DadoDoCatalogoParaOpcoes>(StringComparer.Ordinal)
            {
                [Dado] = new(false, true, [], "Nome do dado"),
                [EdicoesDoEnem.Dado] = new(true, true, [], "Nome do dado"),
            },
        };
    }

    [Fact]
    public void Conferir_VariosDefeitos_RecusaNaOrdemDosAssuntos()
    {
        ProcessoSeletivo processo = ApoioDoEnemComCalculoLocal.ProcessoConformeComEtapaQueCompoeNota();
        processo.DefinirClassificacao(ApoioDoEnemComCalculoLocal.ClassificacaoEnemLocal(QuadroPesoAreaEnemDeTeste.Completo())).IsSuccess.Should().BeTrue();
        OpcoesDoDado generico = new(Dado, [Opcao(Dado, "A", 0), Opcao(Dado, "A", 1)], 3, 2);
        OpcoesDoDado enem = new(EdicoesDoEnem.Dado, [Opcao(EdicoesDoEnem.Dado, "24", 0), Opcao(EdicoesDoEnem.Dado, "2023", 1)], 1, 0);
        ConfiguracaoDeclarada configuracao = Configuracao(processo, generico, enem);

        string[] codigos = [.. ConfiguracaoAptaACongelar.Conferir(processo.Id, configuracao, Cadastros(processo)).Errors
            .Select(static erro => erro.Error.Code).Where(static codigo => codigo.StartsWith("OpcoesDoDado.", StringComparison.Ordinal) || codigo.StartsWith("EdicoesDoEnem.", StringComparison.Ordinal))];

        codigos.Should().Equal(OpcoesDoDadoErrorCodes.OrigemDasOpcoesIncompativel, OpcoesDoDadoErrorCodes.CodigoRepetido,
            OpcoesDoDadoErrorCodes.QuantidadeMinimaMaiorQueMaxima, OpcoesDoDadoErrorCodes.QuantidadeMaximaMaiorQueOpcoes,
            EdicoesDoEnemErrorCodes.AnoDaEdicaoInvalido, EdicoesDoEnemErrorCodes.EdicaoSemLeiaute,
            OpcoesDoDadoErrorCodes.QuantidadeMaximaInvalida, EdicoesDoEnemErrorCodes.QuantidadeMinimaNaoConfiguravel);
    }
    [Fact]
    public void Conferir_ListaVaziaComQuantidades_RecusaMaxima()
    {
        ProcessoSeletivo processo = ProcessoConformeFactory.Criar();
        ConfiguracaoDeclarada configuracao = Configuracao(processo, new OpcoesDoDado(Dado, [], 0, 1));

        ConfiguracaoAptaACongelar.Conferir(processo.Id, configuracao, Cadastros(processo)).Errors
            .Select(static erro => erro.Error.Code).Should().Contain(OpcoesDoDadoErrorCodes.QuantidadeMaximaMaiorQueOpcoes);
    }

    [Theory]
    [InlineData(Dado, false)]
    [InlineData(EdicoesDoEnem.Dado, true)]
    public void Congelar_DadoSemEntrada_RecusaCadaPropriedadeAusente(string codigo, bool enem)
    {
        ProcessoSeletivo processo = ProcessoConformeFactory.Criar();
        ConfiguracaoDeclarada configuracao = ConfiguracaoSemEntrada(processo, codigo);
        IReadOnlyList<FieldError> erros = ConfiguracaoAptaACongelar.Conferir(processo.Id, configuracao, Cadastros(processo)).Errors;

        CausasDeCompletude(erros).Should().Equal(CausasEsperadas(enem));
    }

    [Theory]
    [InlineData(Dado, false)]
    [InlineData(EdicoesDoEnem.Dado, true)]
    public void Retificar_DadoSemEntrada_RecusaCadaPropriedadeAusente(string codigo, bool enem)
    {
        ApoioDaRetificacaoDoProcessoSeletivo.RelogioManual relogio = ApoioDaRetificacaoDoProcessoSeletivo.Relogio();
        ProcessoSeletivo processo = ApoioDaRetificacaoDoProcessoSeletivo.NovoProcessoPublicado(relogio, out VersaoConfiguracao versao);
        ConfiguracaoDeclarada configuracao = ConfiguracaoSemEntrada(processo, codigo);
        CenarioDeCongelamento cenario = new() { Dados = null!, Documento = default, Relogio = relogio };
        Result<VersaoConfiguracao> resultado = processo.Retificar(cenario, configuracao, Cadastros(processo), versao, "Correção");

        CausasDeCompletude(resultado.Errors).Should().Equal(CausasEsperadas(enem));
        PonteiroNoDocumento.Converter(resultado.Errors, configuracao.Origem)
            .Where(static erro => erro.Error.Code == OpcoesDoDadoErrorCodes.ConfiguracaoIncompleta)
            .Should().OnlyContain(static erro => erro.Field == "/coleta/opcoesDosDados");
    }

    private static ConfiguracaoDeclarada ConfiguracaoSemEntrada(ProcessoSeletivo processo, string codigo)
    {
        DadoColetado campo = DadoColetadoDeTeste.Coletando(codigo, 0).ComOrigem(OrigemValoresColeta.OpcoesDoProcesso).Construir();
        ConfiguracaoDeclarada original = Configuracao(processo);
        ColetaDeclarada coleta = original.Coleta;
        campo.VincularFormulario(coleta.Formularios[0]);
        ColetaDeclarada nova = ColetaDeclarada.ComOpcoesDosDados([], [campo], coleta.GruposColetados, coleta.Formularios,
            coleta.TermosExigidos, coleta.RegrasDerivacao, coleta.ReferenciaTemporalDados);
        return new(original.Identidade, original.Cronograma, original.Avaliacao, original.Vagas, original.Exigencias, nova, original.DivulgacaoETaxa);
    }

    private static string[] CausasDeCompletude(IEnumerable<FieldError> erros) =>
        [.. erros.Where(static e => e.Error.Code == OpcoesDoDadoErrorCodes.ConfiguracaoIncompleta).Select(static e => $"{e.Error.Code}:{e.Field}:{e.Error.Message}")];

    private static string[] CausasEsperadas(bool enem)
    {
        string prefixo = $"{OpcoesDoDadoErrorCodes.ConfiguracaoIncompleta}:coleta.opcoesDosDados:Para o dado Nome do dado, preencha ";
        return enem ? [$"{prefixo}as opções.", $"{prefixo}a quantidade máxima de escolhas."]
            : [$"{prefixo}as opções.", $"{prefixo}a quantidade mínima de escolhas.", $"{prefixo}a quantidade máxima de escolhas."];
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Congelar_DoisDadosReferenciadosSemConfiguracao_IdentificaCadaDado(bool retificacao)
    {
        ApoioDaRetificacaoDoProcessoSeletivo.RelogioManual relogio = ApoioDaRetificacaoDoProcessoSeletivo.Relogio();
        VersaoConfiguracao? versao = null;
        ProcessoSeletivo processo = retificacao
            ? ApoioDaRetificacaoDoProcessoSeletivo.NovoProcessoPublicado(relogio, out versao)
            : ProcessoConformeFactory.Criar();
        ConfiguracaoDeclarada configuracao = ConfiguracaoComDuasReferenciasSemOpcoes(processo);
        CadastrosDaConfiguracao cadastros = CadastrosComDuasReferencias(processo);
        CenarioDeCongelamento cenario = new() { Dados = null!, Documento = default, Relogio = relogio };

        Result<VersaoConfiguracao> resultado = retificacao
            ? processo.Retificar(cenario, configuracao, cadastros, versao!, "Correção")
            : processo.Publicar(cenario, configuracao, cadastros);

        ConferirReferenciasAosDoisDados(resultado.Errors, configuracao);
    }

    private static void ConferirReferenciasAosDoisDados(IReadOnlyList<FieldError> causas, ConfiguracaoDeclarada configuracao)
    {
        FieldError[] erros = [.. causas.Where(static e => e.Error.Code == OpcoesDoDadoErrorCodes.OpcaoAindaReferenciada)];
        erros.Select(static e => e.Field).Should().Equal("coleta.opcoesDosDados", "coleta.opcoesDosDados");
        erros.Select(static e => e.Error.Message).Should().Equal(
            "Uma condição ou regra ainda usa uma opção do dado Primeiro dado sem configuração de opções.",
            "Uma condição ou regra ainda usa uma opção do dado Segundo dado sem configuração de opções.");
        PonteiroNoDocumento.Converter(erros, configuracao.Origem).Should().OnlyContain(static e => e.Field == "/coleta/opcoesDosDados");
    }

    [Theory]
    [InlineData(false, false, false)]
    [InlineData(true, false, false)]
    [InlineData(false, true, false)]
    [InlineData(true, true, false)]
    [InlineData(false, true, true)]
    [InlineData(true, true, true)]
    public void Congelar_RecusasPorDado_IdentificaNomeOuAusenciaDoCatalogo(bool retificacao, bool semCatalogo, bool semBloco)
    {
        Result<VersaoConfiguracao> resultado = CongelarComReferencia(retificacao, semCatalogo, semBloco);

        ConferirIdentificacao(resultado.Errors, semCatalogo, semBloco);
    }

    private static Result<VersaoConfiguracao> CongelarComReferencia(bool retificacao, bool semCatalogo, bool semBloco)
    {
        ApoioDaRetificacaoDoProcessoSeletivo.RelogioManual relogio = ApoioDaRetificacaoDoProcessoSeletivo.Relogio();
        VersaoConfiguracao? versao = null;
        ProcessoSeletivo processo = retificacao
            ? ApoioDaRetificacaoDoProcessoSeletivo.NovoProcessoPublicado(relogio, out versao)
            : ProcessoConformeFactory.Criar();
        ConfiguracaoDeclarada configuracao = ConfiguracaoComReferencia(processo, semBloco);
        CadastrosDaConfiguracao cadastros = semCatalogo ? Cadastros(processo) : CadastrosComDuasReferencias(processo);
        CenarioDeCongelamento cenario = new() { Dados = null!, Documento = default, Relogio = relogio };

        return retificacao
            ? processo.Retificar(cenario, configuracao, cadastros, versao!, "Correção")
            : processo.Publicar(cenario, configuracao, cadastros);
    }

    private static void ConferirIdentificacao(IReadOnlyList<FieldError> causas, bool semCatalogo, bool semBloco)
    {
        FieldError[] erros = [.. causas.Where(static e => e.Error.Code == OpcoesDoDadoErrorCodes.ConfiguracaoIncompleta
            || e.Error.Code == OpcoesDoDadoErrorCodes.OpcaoAindaReferenciada)];
        erros.Select(static e => $"{e.Error.Code}:{e.Error.Message}").Should().Equal(CausasDeIdentificacaoEsperadas(semCatalogo, semBloco));
        erros.Should().OnlyContain(e => !e.Error.Message.Contains("PRIMEIRO", StringComparison.Ordinal)
            && !e.Error.Message.Contains("SEGUNDO", StringComparison.Ordinal));
    }

    private static string[] CausasDeIdentificacaoEsperadas(bool semCatalogo, bool semBloco)
    {
        string primeiro = semCatalogo ? "um dado que não está mais no catálogo" : "o dado Primeiro dado";
        string segundo = semCatalogo ? "um dado que não está mais no catálogo" : "o dado Segundo dado";
        string dePrimeiro = semCatalogo ? "de um dado que não está mais no catálogo" : "do dado Primeiro dado";
        string deSegundo = semCatalogo ? "de um dado que não está mais no catálogo" : "do dado Segundo dado";
        return [ReferenciaEsperada(primeiro, dePrimeiro, semBloco), ReferenciaEsperada(segundo, deSegundo, true),
            .. CompletudeEsperada(primeiro, semCatalogo, semBloco), .. CompletudeEsperada(segundo, semCatalogo, true)];
    }

    private static string ReferenciaEsperada(string dado, string deDado, bool semBloco) =>
        $"{OpcoesDoDadoErrorCodes.OpcaoAindaReferenciada}:" + (semBloco
            ? $"Uma condição ou regra ainda usa uma opção {deDado} sem configuração de opções."
            : $"Para {dado}: Uma condição ou regra ainda usa uma opção retirada.");

    private static string[] CompletudeEsperada(string dado, bool semCatalogo, bool semBloco)
    {
        string prefixo = $"{OpcoesDoDadoErrorCodes.ConfiguracaoIncompleta}:Para {dado}";
        if (!semBloco)
        {
            string mensagem = $"{prefixo}: Complete a configuração de opções e limites deste dado antes de publicar.";
            return semCatalogo ? [mensagem] : [mensagem, mensagem, mensagem];
        }
        return semCatalogo ? [$"{prefixo}, preencha as opções."] :
            [$"{prefixo}, preencha as opções.", $"{prefixo}, preencha a quantidade mínima de escolhas.",
                $"{prefixo}, preencha a quantidade máxima de escolhas."];
    }

    private static ConfiguracaoDeclarada ConfiguracaoComReferencia(ProcessoSeletivo processo, bool semBloco)
    {
        ConfiguracaoDeclarada original = ConfiguracaoComDuasReferenciasSemOpcoes(processo);
        ColetaDeclarada coleta = original.Coleta;
        OpcoesDoDado[] opcoes = semBloco ? [] : [new("PRIMEIRO", [], null, null)];
        ColetaDeclarada nova = ColetaDeclarada.ComOpcoesDosDados(opcoes, coleta.Campos, coleta.GruposColetados,
            coleta.Formularios, coleta.TermosExigidos, coleta.RegrasDerivacao, coleta.ReferenciaTemporalDados);
        return new(original.Identidade, original.Cronograma, original.Avaliacao, original.Vagas,
            original.Exigencias, nova, original.DivulgacaoETaxa);
    }

    private static ConfiguracaoDeclarada ConfiguracaoComDuasReferenciasSemOpcoes(ProcessoSeletivo processo)
    {
        ConfiguracaoDeclarada original = Configuracao(processo);
        ColetaDeclarada coleta = original.Coleta;
        DadoColetado[] campos = [.. new[] { "PRIMEIRO", "SEGUNDO" }.Select((codigo, indice) =>
            DadoColetadoDeTeste.Coletando(codigo, indice).ComOrigem(OrigemValoresColeta.OpcoesDoProcesso).Construir())];
        foreach (DadoColetado campo in campos) campo.VincularFormulario(coleta.Formularios[0]);
        ConfiguracaoDerivacaoDado[] regras = [.. campos.Select((campo, indice) => ConfiguracaoDerivacaoDado.Criar($"DERIVADO_{indice}",
            [RegraDerivacaoConfigurada.Criar(0, "SIM", [CondicaoRegraDerivacao.Criar(0, campo.DadoCodigo, Operador.AlgumDe, JsonSerializer.SerializeToElement(new[] { "A" })).Value!]).Value!]).Value!)];
        ColetaDeclarada nova = ColetaDeclarada.ComOpcoesDosDados([], campos, coleta.GruposColetados, coleta.Formularios,
            coleta.TermosExigidos, regras, coleta.ReferenciaTemporalDados);
        return new(original.Identidade, original.Cronograma, original.Avaliacao, original.Vagas, original.Exigencias, nova, original.DivulgacaoETaxa);
    }

    private static CadastrosDaConfiguracao CadastrosComDuasReferencias(ProcessoSeletivo processo)
    {
        CadastrosDaConfiguracao c = Cadastros(processo);
        return new(c.ContagemDePrazos, c.DadosDeModalidade, c.TiposDeAtoUnicos, c.Corretores, c.Protecao, c.MotivosEscolhidos, c.Historico)
        {
            CatalogoDosDados = c.CatalogoDosDados,
            MunicipiosDoGeo = c.MunicipiosDoGeo,
            Precedencias = c.Precedencias,
            Regras = c.Regras,
            DadosParaOpcoes = new Dictionary<string, DadoDoCatalogoParaOpcoes>(StringComparer.Ordinal)
            {
                ["PRIMEIRO"] = new(true, true, [], "Primeiro dado"),
                ["SEGUNDO"] = new(true, true, [], "Segundo dado"),
            },
        };
    }

    [Fact]
    public void Conferir_TodasAsRecusasDasOpcoes_RecusaNaOrdemDosAssuntos()
    {
        ProcessoSeletivo processo = ProcessoConformeFactory.Criar();
        ConfiguracaoDeclarada configuracao = ConfiguracaoComTodasAsRecusas(processo);

        string[] codigos = [.. ConfiguracaoAptaACongelar.Conferir(processo.Id, configuracao, CadastrosComTodasAsRecusas(processo)).Errors
            .Select(static erro => erro.Error.Code).Where(static codigo => codigo.StartsWith("OpcoesDoDado.", StringComparison.Ordinal)
                || codigo.StartsWith("EdicoesDoEnem.", StringComparison.Ordinal))];

        codigos.Should().Equal(CodigosDasRecusasNaOrdem());
    }

    private static ConfiguracaoDeclarada ConfiguracaoComTodasAsRecusas(ProcessoSeletivo processo)
    {
        DadoColetado incompleto = DadoColetadoDeTeste.Coletando("INCOMPLETO", 0).ComOrigem(OrigemValoresColeta.OpcoesDoProcesso).Construir();
        processo.DefinirItens([incompleto]).IsSuccess.Should().BeTrue();
        ConfiguracaoDeclarada original = Configuracao(processo, OpcoesComTodasAsRecusas());
        ColetaDeclarada coleta = original.Coleta;
        ConfiguracaoDerivacaoDado regra = ConfiguracaoDerivacaoDado.Criar("DERIVADO",
            [RegraDerivacaoConfigurada.Criar(0, "SIM", [CondicaoRegraDerivacao.Criar(0, "RELACAO", Operador.AlgumDe, JsonSerializer.SerializeToElement(new[] { "AUSENTE" })).Value!]).Value!]).Value!;
        ColetaDeclarada nova = ColetaDeclarada.ComOpcoesDosDados(coleta.OpcoesDosDados, coleta.Campos, coleta.GruposColetados,
            coleta.Formularios, coleta.TermosExigidos, [regra], coleta.ReferenciaTemporalDados);
        return new(original.Identidade, original.Cronograma, original.Avaliacao, original.Vagas, original.Exigencias, nova, original.DivulgacaoETaxa);
    }

    private static OpcoesDoDado[] OpcoesComTodasAsRecusas() =>
    [
        new(Dado, [Opcao(Dado, "A", 0)], -1, 0),
        new(AtendimentoEspecializado.DadoCondicaoAtendimento, [Opcao(AtendimentoEspecializado.DadoCondicaoAtendimento, "A", 0)], null, null),
        new("UNICO", [Opcao("UNICO", "A", 0)], 0, 1),
        new("RELACAO", [Opcao("RELACAO", "A", 0), Opcao("RELACAO", "A", 1)], 3, 2),
        new(EdicoesDoEnem.Dado, [Opcao(EdicoesDoEnem.Dado, "24", 0), Opcao(EdicoesDoEnem.Dado, "2023", 1)], 0, 0),
    ];

    private static CadastrosDaConfiguracao CadastrosComTodasAsRecusas(ProcessoSeletivo processo)
    {
        CadastrosDaConfiguracao c = Cadastros(processo);
        return new(c.ContagemDePrazos, c.DadosDeModalidade, c.TiposDeAtoUnicos, c.Corretores, c.Protecao, c.MotivosEscolhidos, c.Historico)
        {
            CatalogoDosDados = c.CatalogoDosDados,
            MunicipiosDoGeo = c.MunicipiosDoGeo,
            Precedencias = c.Precedencias,
            Regras = c.Regras,
            DadosParaOpcoes = CatalogoComTodasAsRecusas(),
        };
    }

    private static Dictionary<string, DadoDoCatalogoParaOpcoes> CatalogoComTodasAsRecusas() => new(StringComparer.Ordinal)
    {
        [Dado] = new(false, true, [], "Nome do dado"),
        ["UNICO"] = new(true, false, [], "Nome do dado"),
        ["RELACAO"] = new(true, true, [], "Nome do dado"),
        [EdicoesDoEnem.Dado] = new(true, true, [], "Nome do dado"),
        ["INCOMPLETO"] = new(true, true, [], "Nome do dado"),
    };

    private static string[] CodigosDasRecusasNaOrdem() =>
    [
        OpcoesDoDadoErrorCodes.OrigemDasOpcoesIncompativel, OpcoesDoDadoErrorCodes.QuantidadeMinimaInvalida,
        OpcoesDoDadoErrorCodes.QuantidadeMaximaInvalida, OpcoesDoDadoErrorCodes.GeridasPeloAtendimentoEspecializado,
        OpcoesDoDadoErrorCodes.LimitesNaoPermitidos, OpcoesDoDadoErrorCodes.LimitesNaoPermitidos,
        OpcoesDoDadoErrorCodes.CodigoRepetido, OpcoesDoDadoErrorCodes.QuantidadeMinimaMaiorQueMaxima,
        OpcoesDoDadoErrorCodes.QuantidadeMaximaMaiorQueOpcoes, EdicoesDoEnemErrorCodes.AnoDaEdicaoInvalido,
        EdicoesDoEnemErrorCodes.EdicaoSemLeiaute, OpcoesDoDadoErrorCodes.QuantidadeMaximaInvalida,
        EdicoesDoEnemErrorCodes.QuantidadeMinimaNaoConfiguravel, OpcoesDoDadoErrorCodes.OpcaoAindaReferenciada,
        EdicoesDoEnemErrorCodes.ConfiguracaoNaoPermitida, OpcoesDoDadoErrorCodes.ConfiguracaoIncompleta,
        OpcoesDoDadoErrorCodes.ConfiguracaoIncompleta, OpcoesDoDadoErrorCodes.ConfiguracaoIncompleta,
    ];

    [Fact]
    public void Retificar_ConfiguracaoComOpcoesInvalidas_RecusaMesmasRegras()
    {
        ApoioDaRetificacaoDoProcessoSeletivo.RelogioManual relogio = ApoioDaRetificacaoDoProcessoSeletivo.Relogio();
        ProcessoSeletivo processo = ApoioDaRetificacaoDoProcessoSeletivo.NovoProcessoPublicado(relogio, out VersaoConfiguracao versao);
        OpcoesDoDado opcoes = new(Dado, [Opcao(Dado, "A", 0), Opcao(Dado, "A", 1)], 3, 2);
        CenarioDeCongelamento cenario = new() { Dados = null!, Documento = default, Relogio = relogio };

        Result<VersaoConfiguracao> resultado = processo.Retificar(cenario, Configuracao(processo, opcoes), Cadastros(processo), versao, "Correção");

        resultado.Errors.Select(static erro => erro.Error.Code).Should().ContainInOrder(
            OpcoesDoDadoErrorCodes.OrigemDasOpcoesIncompativel, OpcoesDoDadoErrorCodes.CodigoRepetido,
            OpcoesDoDadoErrorCodes.QuantidadeMinimaMaiorQueMaxima, OpcoesDoDadoErrorCodes.QuantidadeMaximaMaiorQueOpcoes);
    }

    [Fact]
    public void Conferir_CodigoInvalido_CortaContagemEPreservaPosicao()
    {
        ProcessoSeletivo processo = ProcessoConformeFactory.Criar();
        OpcoesDoDadoNoDocumento[] documento = [new(0, Dado,
            [new(0, "", "Inválida"), new(1, "A", "A"), new(2, "A", "A")], 1, 3)];
        ConfiguracaoDeclarada configuracao = Configuracao(processo, LeituraDasOpcoesDosDados.Declarar(documento))
            .ComOrigemDoDocumento(OrigemNoDocumento.Reunir([LeituraDasOpcoesDosDados.Origem(documento),
                OrigemNoDocumento.SoComPartesRecusadas([.. LeituraDasOpcoesDosDados.Recusas(documento)])]));

        IReadOnlyList<FieldError> erros = PonteiroNoDocumento.Converter(
            ConfiguracaoAptaACongelar.Conferir(processo.Id, configuracao, Cadastros(processo)).Errors, configuracao.Origem);

        erros.Should().Contain(e => e.Error.Code == OpcoesDoDadoErrorCodes.CodigoRepetido && e.Field == "/coleta/opcoesDosDados/0/opcoes/2/codigo");
        erros.Should().NotContain(e => e.Error.Code == OpcoesDoDadoErrorCodes.QuantidadeMaximaMaiorQueOpcoes);
    }

    [Fact]
    public void Declaracoes_LimitesEmValorUnico_CortaRegrasQueLeemQuantidades()
    {
        ProcessoSeletivo processo = ProcessoConformeFactory.Criar();
        OpcoesDoDado opcoes = new(Dado, [Opcao(Dado, "A", 0)], -1, 0);
        ContextoDaConferencia contexto = ContextoComDadoDeValorUnico(processo, opcoes);

        ConferenciaDasOpcoesAoCongelar.Declaracoes(contexto).Select(static e => e.Error.Code).Should()
            .Equal(OpcoesDoDadoErrorCodes.LimitesNaoPermitidos, OpcoesDoDadoErrorCodes.LimitesNaoPermitidos);
    }

    private static ContextoDaConferencia ContextoComDadoDeValorUnico(ProcessoSeletivo processo, OpcoesDoDado opcoes)
    {
        DadoDoCatalogoParaOpcoes catalogo = new(true, false, [], "Nome do dado");
        ContextoDaConferencia contexto = ContextoDaConferencia.De(Configuracao(processo, opcoes), Cadastros(processo));
        CadastrosDaConfiguracao c = Cadastros(processo);
        CadastrosDaConfiguracao unico = new(c.ContagemDePrazos, c.DadosDeModalidade, c.TiposDeAtoUnicos, c.Corretores, c.Protecao, c.MotivosEscolhidos)
        {
            CatalogoDosDados = c.CatalogoDosDados,
            MunicipiosDoGeo = c.MunicipiosDoGeo,
            Precedencias = c.Precedencias,
            DadosParaOpcoes = new Dictionary<string, DadoDoCatalogoParaOpcoes>(StringComparer.Ordinal) { [Dado] = catalogo },
        };
        return ContextoDaConferencia.De(contexto.Configuracao, unico);
    }

    [Fact]
    public void OpcoesInvalidas_PainelMostraCadaCausaDaConferencia()
    {
        ProcessoSeletivo processo = ProcessoConformeFactory.Criar();
        OpcoesDoDado opcoes = new(Dado, [Opcao(Dado, "A", 0), Opcao(Dado, "A", 1)], 3, 2);
        ConfiguracaoDeclarada configuracao = Configuracao(processo, opcoes);
        CadastrosDaConfiguracao cadastros = Cadastros(processo);
        IReadOnlyList<FieldError> causas = ConferenciaDasOpcoesAoCongelar.Conferir(configuracao, cadastros.DadosParaOpcoes);
        IReadOnlyList<FieldError> congelamento = ConfiguracaoAptaACongelar.Conferir(processo.Id, configuracao, cadastros).Errors;
        IReadOnlyList<ItemConformidade> painel = ChecklistDeConformidade.AvaliarConformidade(configuracao, cadastros);

        causas.Should().HaveCount(4);
        foreach (FieldError causa in PonteiroNoDocumento.Converter(causas, configuracao.Origem))
        {
            congelamento.Should().Contain(erro => erro.Error == causa.Error);
            painel.Should().Contain(item => !item.Ok && item.Codigo == $"{causa.Error.Code}:{causa.Field}");
        }
    }

}
