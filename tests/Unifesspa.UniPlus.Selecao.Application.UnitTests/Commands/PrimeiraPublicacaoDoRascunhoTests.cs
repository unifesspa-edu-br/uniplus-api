namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.Rascunhos;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Vagas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.PublicacaoDeTeste;

/// <summary>
/// A primeira publicação que parte do rascunho: o instante já vem lido, a declaração conferida é a do documento, com a posição
/// enviada de cada parte, e os motivos escolhidos vêm do documento, sem consultar o que está gravado para o processo.
/// </summary>
public sealed class PrimeiraPublicacaoDoRascunhoTests
{
    private const string DocumentoComAPrimeiraFaseRecusada = """
        {
          "identificacao": { "nome": "Processo de Teste", "unidadeAdministradoraCodigo": "CEPS" },
          "cronograma": { "fases": [
            { "chave": "sem_tipo", "tipoFaseCodigo": "TIPO_INEXISTENTE", "unidadeResponsavelCodigo": "CEPS" },
            { "chave": "inscricao", "tipoFaseCodigo": "INSCRICAO", "unidadeResponsavelCodigo": "CEPS" },
            { "chave": "recurso", "tipoFaseCodigo": "RECURSO", "unidadeResponsavelCodigo": "CEPS" }
          ] }
        }
        """;

    // A primeira fase tem tipo fora do catálogo: a leitura recusa a fase e corta o formulário ligado a ela, sem causa própria.
    private const string DocumentoComFormularioDeFaseRecusada = """
        {
          "identificacao": { "nome": "Processo de Teste", "unidadeAdministradoraCodigo": "CEPS" },
          "cronograma": { "fases": [
            { "chave": "sem_tipo", "tipoFaseCodigo": "TIPO_INEXISTENTE", "unidadeResponsavelCodigo": "CEPS" },
            { "chave": "inscricao", "tipoFaseCodigo": "INSCRICAO", "unidadeResponsavelCodigo": "CEPS" },
            { "chave": "recurso", "tipoFaseCodigo": "RECURSO", "unidadeResponsavelCodigo": "CEPS" }
          ] },
          "formularios": [
            {
              "codigo": "FORMULARIO_DA_FASE_RECUSADA",
              "obrigatorio": true,
              "titulo": "Fase recusada",
              "faseChave": "sem_tipo",
              "paginas": [
                { "codigo": "DADOS", "tipo": "SECAO", "titulo": "Dados" },
                { "codigo": "REVISAO", "tipo": "BLOCO", "bloco": "REVISAO_E_ACEITE", "titulo": "Revisão" }
              ]
            }
          ],
          "documentosExigidos": {
            "exigencias": [
              { "chave": "foto", "faseChave": "inscricao", "tipoDocumentoCodigo": "LAUDO_MEDICO", "aplicabilidade": "GERAL", "obrigatorio": true, "formularioCodigo": "FORMULARIO_DA_FASE_RECUSADA" }
            ],
            "regrasDeComprovacao": [
              { "forma": "TODOS_OS_ITENS", "itens": [ { "forma": "DOCUMENTO", "exigenciaChave": "foto" } ] }
            ]
          }
        }
        """;

    // A lista completa da conferência do documento acima: as pendências do documento montado à mão e a recusa da fase, sem a do formulário.
    private static readonly (string? Campo, string Codigo)[] RecusasDaConferencia =
    [
        ("/identificacao/tipoProcessoCodigo", "ProcessoSeletivo.TipoProcessoAusente"),
        ("/identificacao/origemCandidatos", "ProcessoSeletivo.OrigemCandidatosAusente"),
        ("/identificacao/identificadorLegivel", "ProcessoSeletivo.IdentificadorLegivelAusente"),
        ("/identificacao/localidadeCodigoIbge", "ProcessoSeletivo.LocalidadeAusente"),
        ("/distribuicaoVagas", "ProcessoSeletivo.ConformidadeInsuficiente"),
        ("/distribuicaoVagas", "ProcessoSeletivo.ConformidadeInsuficiente"),
        ("/classificacao", "ProcessoSeletivo.ConformidadeInsuficiente"),
        ("/taxaDeInscricao", "ProcessoSeletivo.ConformidadeInsuficiente"),
        ("/fada", "ProcessoSeletivo.ConformidadeInsuficiente"),
        ("/cronograma/fases/0/tipoFaseCodigo", "FaseCronograma.TipoFaseNaoEncontrado"),
        ("/cronograma/fases/1", "FaseCronograma.JanelaObrigatoriaEmDataNoEdital"),
        ("/cronograma/fases/2", "FaseCronograma.JanelaObrigatoriaEmDataNoEdital"),
        ("/documentosExigidos/exigencias/0/prazoDeEmissao", "PrazoDeEmissao.EscolhaNaoDeclarada"),
        ("/documentosExigidos/exigencias/0/validade", "ValidadeDoDocumento.EscolhaNaoDeclarada"),
        ("/documentosExigidos/exigencias/0", "ProcessoSeletivo.ConformidadeInsuficiente"),
        ("/provaPresencial", "ProvaPresencial.PorDeclarar"),
        ("/importacao", "ImportacaoDoResultado.PorDeclarar"),
        ("periodoInscricaoInicio", "ProcessoSeletivo.PeriodoInscricaoObrigatorioSemFaseDeColeta"),
        ("periodoInscricaoFim", "ProcessoSeletivo.PeriodoInscricaoObrigatorioSemFaseDeColeta"),
    ];

    private static readonly DateTimeOffset InstanteLido = new(2026, 11, 28, 9, 30, 0, TimeSpan.Zero);

    [Fact(DisplayName = "O instante é o que o comando já leu: o relógio não é consultado de novo")]
    public void LerOInstante_DevolveOInstanteRecebidoSemConsultarORelogio()
    {
        TimeProvider relogio = Substitute.For<TimeProvider>();
        LeituraDoInstanteDoComando instantes = new(relogio, new ResolvedorFusoDeTeste());
        InstanteDoComando lido = new(InstanteLido, new DateOnly(2026, 11, 28));
        OrigemDoCongelamento origem = new PrimeiraPublicacaoDoRascunho(lido, OrigemNoDocumento.Identidade, [], []);

        Result<InstanteDoComando> instante = origem.LerOInstante(instantes);

        instante.Value.Should().Be(lido);
        relogio.DidNotReceive().GetUtcNow();
    }

    [Fact(DisplayName = "A publicação do rascunho tem a mesma versão, o mesmo estado e o mesmo momento da publicação de abertura")]
    public void PublicacaoDoRascunho_MantemOQueEDaAbertura()
    {
        OrigemDoCongelamento origem = new PrimeiraPublicacaoDoRascunho(new(InstanteLido, new DateOnly(2026, 11, 28)), OrigemNoDocumento.Identidade, [], []);

        origem.NumeroDaVersaoQueNasce.Should().Be(VersaoConfiguracao.NumeroDaAbertura);
        origem.DescricaoDaOperacao.Should().Be(new PrimeiraPublicacao().DescricaoDaOperacao);
        origem.Retificacao.Should().BeNull();
    }

    [Fact(DisplayName = "A declaração conferida da publicação gravada é a do processo, sem origem de documento")]
    public void DeclaracaoConferida_DaPublicacaoGravada_EADoProcesso()
    {
        ProcessoSeletivo processo = NovoProcessoConforme();

        ConfiguracaoDeclarada conferida = new PrimeiraPublicacao().DeclaracaoConferida(processo);

        conferida.Origem.Should().BeSameAs(OrigemNoDocumento.Identidade);
    }

    [Fact(DisplayName = "A declaração conferida do rascunho é a do processo com a posição enviada de cada fase")]
    public async Task DeclaracaoConferida_DoRascunho_TemAPosicaoEnviada()
    {
        (ProcessoSeletivo processo, ConfiguracaoLida lida) = await ProcessoDoDocumentoAsync();
        OrigemDoCongelamento origem = OrigemDoRascunho(lida);

        ConfiguracaoDeclarada conferida = origem.DeclaracaoConferida(processo);

        processo.Declaracao().Origem.Should().BeSameAs(OrigemNoDocumento.Identidade);
        Enumerable.Range(0, 2).Select(posicao => conferida.Origem.PosicaoDeOrigem("fases", posicao)).Should().Equal(1, 2);
    }

    [Fact(DisplayName = "As opções incompletas do documento sobrevivem à montagem do processo para a conferência")]
    public void DeclaracaoConferida_OpcoesVazias_PreservaConfiguracaoDoDocumento()
    {
        ProcessoSeletivo processo = NovoProcessoConforme();
        OpcoesDoDado[] opcoes = [new("DADO_DE_TESTE", [], null, null)];
        OrigemDoCongelamento origem = new PrimeiraPublicacaoDoRascunho(
            new(InstanteLido, new DateOnly(2026, 11, 28)), OrigemNoDocumento.Identidade, [], opcoes);

        ConfiguracaoDeclarada conferida = origem.DeclaracaoConferida(processo);

        conferida.Coleta.OpcoesDosDados.Should().BeEquivalentTo(opcoes);
    }

    [Fact(DisplayName = "A conferência da primeira publicação aponta a posição que a fase tem no documento enviado")]
    public async Task Conferencia_ApontaAPosicaoEnviada()
    {
        (ProcessoSeletivo processo, ConfiguracaoLida lida) = await ProcessoDoDocumentoAsync();
        OrigemDoCongelamento origem = OrigemDoRascunho(lida);

        Result<ConfiguracaoConferida> conferida = await ConferirAsync(processo, origem);

        conferida.IsFailure.Should().BeTrue();
        string?[] campos = [.. conferida.Errors.Select(static causa => causa.Field)];
        campos.Should().Contain(campo => campo!.StartsWith("/cronograma/fases/1", StringComparison.Ordinal));
        campos.Should().NotContain(campo => campo!.StartsWith("/cronograma/fases/0", StringComparison.Ordinal));
    }

    [Fact(DisplayName = "A conferência da primeira publicação não acusa o documento de fase aceita de formulário inexistente quando a fase do formulário foi recusada")]
    public async Task Conferencia_FaseRecusadaComFormularioCitadoPorDocumentoDeFaseAceita_SaiASemInexistencia()
    {
        CenarioDoRascunho cenario = new();
        cenario.TiposFase.ListarVivasPorCodigosAsync(default!, default).ReturnsForAnyArgs([Fase("INSCRICAO"), Fase("RECURSO")]);
        cenario.TiposDeDocumento.ListarVivosPorCodigosAsync(default!, default).ReturnsForAnyArgs([CadastrosVivos.TipoDocumento("LAUDO_MEDICO")]);

        Result<ConfiguracaoLida> lida = await cenario.Leitura.LerAsync(
            JsonNode.Parse(DocumentoComFormularioDeFaseRecusada)!.AsObject(), VersaoConfiguracao.NumeroDaAbertura, CancellationToken.None);
        lida.IsSuccess.Should().BeTrue(lida.Error?.Message);
        ProcessoSeletivo processo = ProcessoSeletivo.NascerDoDocumentoDoRascunho(Guid.CreateVersion7(), CenarioDoRascunho.Ceps.Id, lida.Value!.Configuracao);
        PrimeiraPublicacaoDoRascunho origem = OrigemDoRascunho(lida.Value);
        Result<ConfiguracaoConferida> conferida = await ConferirAsync(processo, origem, ServicosComAUnidadeDoRascunho(processo));
        conferida.Errors.Select(static causa => (causa.Field, causa.Error.Code)).Should().Equal(RecusasDaConferencia);
    }

    [Fact(DisplayName = "Os motivos escolhidos vêm do documento e a conferência não consulta os gravados para o processo")]
    public async Task Motivos_VemDoDocumento_SemConsultarOGravado()
    {
        ProcessoSeletivo processo = NovoProcessoConforme();
        ServicosDoCongelamentoDeTeste servicos = ServicosDoCongelamentoDeTeste.Para(processo);
        OrigemDoCongelamento origem = new PrimeiraPublicacaoDoRascunho(new(InstanteLido, new DateOnly(2026, 11, 28)), OrigemNoDocumento.Identidade, [], []);

        MotivosEscolhidos escolhidos = await origem.EscolhaDeMotivosAsync(servicos.MotivosEscolhidos, processo.Id, CancellationToken.None);

        escolhidos.QueCompoemAVersao(LugaresDaDecisao.Da(processo.Declaracao())).Should().BeEmpty();
        await servicos.MotivosEscolhidos.DidNotReceiveWithAnyArgs().ListarEscolhaAtualComOrigemAsync(default, default);
    }

    [Fact(DisplayName = "A publicação gravada continua lendo os motivos escolhidos gravados para o processo")]
    public async Task Motivos_DaPublicacaoGravada_VemDoGravado()
    {
        ProcessoSeletivo processo = NovoProcessoConforme();
        ServicosDoCongelamentoDeTeste servicos = ServicosDoCongelamentoDeTeste.Para(processo);

        MotivosEscolhidos escolhidos = await new PrimeiraPublicacao().EscolhaDeMotivosAsync(servicos.MotivosEscolhidos, processo.Id, CancellationToken.None);

        escolhidos.QueCompoemAVersao(LugaresDaDecisao.Da(processo.Declaracao())).Should().NotBeEmpty();
        await servicos.MotivosEscolhidos.Received(1).ListarEscolhaAtualComOrigemAsync(processo.Id, Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "A conferência do rascunho lê os motivos escolhidos do documento e não consulta os gravados")]
    public async Task Conferencia_NaoConsultaOsMotivosGravados()
    {
        (ProcessoSeletivo processo, ConfiguracaoLida lida) = await ProcessoDoDocumentoAsync();
        ServicosDoCongelamentoDeTeste servicos = ServicosDoCongelamentoDeTeste.Para(processo);

        await ConferirAsync(processo, OrigemDoRascunho(lida), servicos);

        await servicos.MotivosEscolhidos.DidNotReceiveWithAnyArgs().ListarEscolhaAtualComOrigemAsync(default, default);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Conferencia_PreenchimentoRecusado_ConsideraMomentoDoDocumento(bool temMomento)
    {
        CenarioDoRascunho cenario = new();
        JsonObject documento = JsonNode.Parse(DocumentoComAPrimeiraFaseRecusada)!.AsObject();
        documento["preenchimentoDasVagas"] = temMomento
            ? JsonNode.Parse("""{"regraDoMomentoDoRemanejamento":{"codigo":"MOMENTO","versao":"v1"}}""") : new JsonObject();
        RascunhoDeProcessoSeletivo rascunho = cenario.ExisteUmRascunhoNaRevisao1(CenarioDoRascunho.Ceps, documento.ToJsonString());
        ConfiguracaoDoRascunhoAPublicar montagem = new(cenario.Leitura, cenario.UnidadesDoDocumento);
        Result<ConfiguracaoDoRascunho> montada = await montagem.MontarAsync(rascunho, new(InstanteLido, new DateOnly(2026, 11, 28)), CancellationToken.None);
        montada.IsSuccess.Should().BeTrue();
        Result<ConfiguracaoConferida> conferida = await ConferirAsync(montada.Value!.Processo, montada.Value.Origem);
        conferida.Errors.Should().Contain(e => e.Error.Code == PreenchimentoDasVagasErrorCodes.RegraDeOcupacaoObrigatoria);
        conferida.Errors.Any(e => e.Error.Code == PreenchimentoDasVagasErrorCodes.RegraDoMomentoObrigatoria).Should().Be(!temMomento);
    }

    private static PrimeiraPublicacaoDoRascunho OrigemDoRascunho(ConfiguracaoLida lida) =>
        new PrimeiraPublicacaoDoRascunho(new(InstanteLido, new DateOnly(2026, 11, 28)), lida.Configuracao.Origem, lida.MotivosEscolhidos, lida.Configuracao.Coleta.OpcoesDosDados);

    private static async Task<(ProcessoSeletivo Processo, ConfiguracaoLida Lida)> ProcessoDoDocumentoAsync()
    {
        CenarioDoRascunho cenario = new();
        cenario.TiposFase.ListarVivasPorCodigosAsync(default!, default).ReturnsForAnyArgs([Fase("INSCRICAO"), Fase("RECURSO")]);

        Result<ConfiguracaoLida> lida = await cenario.Leitura.LerAsync(
            JsonNode.Parse(DocumentoComAPrimeiraFaseRecusada)!.AsObject(), VersaoConfiguracao.NumeroDaAbertura, CancellationToken.None);
        lida.IsSuccess.Should().BeTrue(lida.Error?.Message);

        return (ProcessoSeletivo.NascerDoDocumentoDoRascunho(Guid.CreateVersion7(), CenarioDoRascunho.Ceps.Id, lida.Value!.Configuracao), lida.Value);
    }

    private static async Task<Result<ConfiguracaoConferida>> ConferirAsync(
        ProcessoSeletivo processo, OrigemDoCongelamento origem, ServicosDoCongelamentoDeTeste? servicos = null)
    {
        servicos ??= ServicosDoCongelamentoDeTeste.Para(processo);
        EditalDeclarado edital = new(null, null, null, Guid.CreateVersion7(), null);
        Result<AtoEDocumentoConferidos> ato = await servicos.AtoEDocumento().ConferirAsync(processo.Id, edital, NovoAto(), origem, CancellationToken.None);
        ato.IsSuccess.Should().BeTrue(ato.Error?.Message);

        return await servicos.Conferencia().ConferirAsync(processo, edital, ato.Value!, origem, CancellationToken.None);
    }

    // A conferência reconfere a unidade de cada fase no cadastro vivo: a do rascunho tem id próprio e precisa estar viva para a conferência julgar a configuração.
    private static ServicosDoCongelamentoDeTeste ServicosComAUnidadeDoRascunho(ProcessoSeletivo processo) =>
        ServicosDoCongelamentoDeTeste.Para(processo).ComUnidades(
            ResolvedorDeUnidadeDeTeste.Com(new UnidadeResponsavelSnapshot(
                CenarioDoRascunho.Ceps.Id, CenarioDoRascunho.Ceps.Codigo, CenarioDoRascunho.Ceps.Sigla, CenarioDoRascunho.Ceps.Nome)));

    private static TipoFaseView Fase(string codigo) =>
        new(Guid.CreateVersion7(), codigo, $"Fase {codigo}", null, false, false, null, false, false, false, "NO_EDITAL");
}
