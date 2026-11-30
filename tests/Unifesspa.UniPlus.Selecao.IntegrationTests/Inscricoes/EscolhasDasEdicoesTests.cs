namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Authorization.Projecao;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Comprovantes;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.Comprovantes;
using Unifesspa.UniPlus.Selecao.Application.Services.InscricaoAdministrativa;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Leiautes;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Opcoes;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes.CenarioDeInscricaoPublicada;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes.ProcessosDeInscricaoDeTeste;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes.PublicacaoDoProcessoDeTeste;

[Trait("Category", "Integration")]
[Collection(InscricaoSobreProcessoPublicadoColecao.Nome)]
public sealed class EscolhasDasEdicoesTests
{
    private const string Dado = "EDICOES_DO_ENEM";
    private readonly CenarioDeInscricaoPublicada _cenario;

    public EscolhasDasEdicoesTests(InscricaoDbFixture fixture) => _cenario = new CenarioDeInscricaoPublicada(fixture);

    [Fact]
    public async Task Envio_EdicaoRepetida_RecusaNaSegundaPosicao()
    {
        await using UniPlusDbContext db = _cenario.CriarDbContext();
        ProcessoSeletivo processo = Processo(nameof(Envio_EdicaoRepetida_RecusaNaSegundaPosicao));
        (Guid processoId, _) = await PublicarEDivulgarAsync(db, processo);
        string etag = await _cenario.IniciarComoFernandaAsync(db, processoId);

        Result<ReciboDaInscricaoDto> resultado = await _cenario.EnviarAsync(db, processoId, Pedido(processo, "2024", "2024"), etag, "00000901");

        resultado.Errors.Should().Contain(e => e.Field == Dado + "[1]" && e.Error.Code == InscricaoErrorCodes.ValorRepetido);
    }

    [Fact]
    public async Task EscolhaForaDaOferta_NoRascunhoENoEnvio_ERecusada()
    {
        await using UniPlusDbContext db = _cenario.CriarDbContext();
        ProcessoSeletivo processo = Processo(nameof(EscolhaForaDaOferta_NoRascunhoENoEnvio_ERecusada));
        (Guid processoId, _) = await PublicarEDivulgarAsync(db, processo);
        string etag = await _cenario.IniciarComoFernandaAsync(db, processoId);
        InscricaoRequest pedido = Pedido(processo, "2024", "2026");

        Result<InscricaoDto> rascunho = await _cenario.SalvarAsync(db, processoId, pedido, etag);
        Result<ReciboDaInscricaoDto> envio = await _cenario.EnviarAsync(db, processoId, pedido, etag, "00000902");

        rascunho.Errors.Should().Contain(e => e.Field == Dado + "[1]" && e.Error.Code == InscricaoErrorCodes.OpcaoNaoPermitida);
        envio.Errors.Should().Contain(e => e.Field == Dado + "[1]" && e.Error.Code == InscricaoErrorCodes.OpcaoNaoPermitida);
    }

    [Fact]
    public async Task Envio_OpcaoNaoPermitidaERepeticao_RecusaNaOrdem()
    {
        await using UniPlusDbContext db = _cenario.CriarDbContext();
        ProcessoSeletivo processo = Processo(nameof(Envio_OpcaoNaoPermitidaERepeticao_RecusaNaOrdem));
        (Guid processoId, _) = await PublicarEDivulgarAsync(db, processo);
        string etag = await _cenario.IniciarComoFernandaAsync(db, processoId);

        Result<ReciboDaInscricaoDto> resultado = await _cenario.EnviarAsync(db, processoId, Pedido(processo, "2026", "2024", "2024"), etag, "00000906");

        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            (Dado + "[0]", InscricaoErrorCodes.OpcaoNaoPermitida),
            (Dado + "[2]", InscricaoErrorCodes.ValorRepetido));
    }

    [Fact]
    public async Task Envio_EdicoesOcultasComValoresInvalidos_Aceita()
    {
        await using UniPlusDbContext db = _cenario.CriarDbContext();
        ProcessoSeletivo processo = Processo(nameof(Envio_EdicoesOcultasComValoresInvalidos_Aceita), ocultavel: true);
        (Guid processoId, _) = await PublicarEDivulgarAsync(db, processo);
        string etag = await _cenario.IniciarComoFernandaAsync(db, processoId);
        InscricaoRequest pedido = PedidoDeEnvio(processo, RespostasOcultasInvalidas());

        Result<ReciboDaInscricaoDto> resultado = await _cenario.EnviarAsync(db, processoId, pedido, etag, "00000907");

        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message ?? string.Join("; ", resultado.Errors.Select(static e => $"{e.Field}: {e.Error.Code}")));
        resultado.Errors.Should().BeEmpty();
    }

    [Fact]
    public async Task Envio_RespostaInvalidaGuardadaOcultaQueFicaVisivel_Recusa()
    {
        await using UniPlusDbContext db = _cenario.CriarDbContext();
        ProcessoSeletivo processo = Processo(nameof(Envio_RespostaInvalidaGuardadaOcultaQueFicaVisivel_Recusa), ocultavel: true);
        (Guid processoId, _) = await PublicarEDivulgarAsync(db, processo);
        string etag = await _cenario.IniciarComoFernandaAsync(db, processoId);
        InscricaoRequest oculto = PedidoDeEnvio(processo, RespostasOcultas());
        Result<InscricaoDto> salvo = await _cenario.SalvarAsync(db, processoId, oculto, etag);
        salvo.IsSuccess.Should().BeTrue();
        InscricaoRequest visivel = PedidoDeEnvio(processo, RespostasVisiveis());
        Result<ReciboDaInscricaoDto> envio = await _cenario.EnviarAsync(db, processoId, visivel, salvo.Value!.ETag, "00000909");
        envio.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal((Dado + "[1]", InscricaoErrorCodes.ValorRepetido));
    }

    private static Dictionary<string, JsonElement> RespostasOcultasInvalidas() => new()
    {
        ["INFORMAR_ENEM"] = JsonSerializer.SerializeToElement(false),
        [Dado] = JsonSerializer.SerializeToElement(new[] { "2026", "2026" }),
    };

    private static Dictionary<string, JsonElement> RespostasVisiveis() => new()
    {
        ["INFORMAR_ENEM"] = JsonSerializer.SerializeToElement(true),
    };

    private static Dictionary<string, JsonElement> RespostasOcultas() => new()
    {
        ["INFORMAR_ENEM"] = JsonSerializer.SerializeToElement(false),
        [Dado] = JsonSerializer.SerializeToElement(new[] { "2024", "2024" }),
    };

    [Fact]
    public async Task Envio_CampoObrigatorioComOpcaoInvalida_RecusaSomenteOpcaoNaoPermitida()
    {
        await using UniPlusDbContext db = _cenario.CriarDbContext();
        ProcessoSeletivo processo = Processo(nameof(Envio_CampoObrigatorioComOpcaoInvalida_RecusaSomenteOpcaoNaoPermitida), obrigatorio: true);
        (Guid processoId, _) = await PublicarEDivulgarAsync(db, processo);
        string etag = await _cenario.IniciarComoFernandaAsync(db, processoId);

        Result<ReciboDaInscricaoDto> resultado = await _cenario.EnviarAsync(db, processoId, Pedido(processo, "2026"), etag, "00000908");

        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal((Dado + "[0]", InscricaoErrorCodes.OpcaoNaoPermitida));
    }

    [Fact]
    public async Task PrimeiroEnvio_AposRetificacao_UsaVersaoVigenteEMostraEdicoes()
    {
        await using UniPlusDbContext db = _cenario.CriarDbContext();
        ProcessoSeletivo original = Processo(nameof(PrimeiroEnvio_AposRetificacao_UsaVersaoVigenteEMostraEdicoes));
        (Guid processoId, DadosEdital dados) = await PublicarEDivulgarAsync(db, original);
        await _cenario.IniciarComoFernandaAsync(db, processoId);
        Guid versaoAnterior = (await _cenario.RelerAsync(processoId)).Inscricao.Formulario.VersaoFormularioId;
        ProcessoSeletivo retificado = await RetificarOfertaAsync(nameof(PrimeiroEnvio_AposRetificacao_UsaVersaoVigenteEMostraEdicoes), processoId, dados);
        await using UniPlusDbContext leitura = _cenario.CriarDbContext();
        Result<InscricaoDto> lida = await _cenario.ObterAsync(leitura, processoId, UsuarioComCpf(PersonasDeTeste.FernandaDrumond));
        lida.IsSuccess.Should().BeTrue(lida.Error?.Message);
        lida.Value!.Formulario.VersaoFormularioId.Should().NotBe(versaoAnterior);
        await EnviarEdicaoRetificadaAsync(leitura, processoId, retificado, lida.Value.ETag);
        await ConferirInscricaoRetificadaAsync(leitura, processoId, lida.Value.Formulario.VersaoFormularioId);
    }

    private async Task ConferirInscricaoRetificadaAsync(UniPlusDbContext leitura, Guid processoId, Guid versaoVigente)
    {
        (Inscricao inscricao, _) = await _cenario.RelerAsync(processoId);
        inscricao.Formulario.VersaoFormularioId.Should().Be(versaoVigente);
        await ConferirEdicaoRetificadaAsync(leitura, processoId, inscricao);
    }

    private async Task EnviarEdicaoRetificadaAsync(UniPlusDbContext db, Guid processoId, ProcessoSeletivo processo, string etag)
    {
        Result<ReciboDaInscricaoDto> envio = await _cenario.EnviarAsync(db, processoId, Pedido(processo, "2026"), etag, "00000909");
        envio.IsSuccess.Should().BeTrue(envio.Error?.Message ?? string.Join("; ", envio.Errors.Select(static e => $"{e.Field}: {e.Error.Code}")));
    }

    private async Task<ProcessoSeletivo> RetificarOfertaAsync(string nome, Guid processoId, DadosEdital dados)
    {
        ProcessoSeletivo retificado = Processo(nome);
        DefinirEdicoesDoEnem(retificado,
            [OpcaoDoDado.Criar(Dado, "2026", "ENEM 2026 retificado", 0).Value!], 1);
        await using UniPlusDbContext divulgacao = _cenario.CriarDbContext();
        await DivulgarRetificacaoAsync(divulgacao, processoId, retificado, dados);
        return retificado;
    }

    private static async Task ConferirEdicaoRetificadaAsync(UniPlusDbContext leitura, Guid processoId, Inscricao inscricao)
    {
        InscricaoAdministrativaDto administrativa = await MontarAdministrativaAsync(leitura, processoId, inscricao);
        JsonElement valor = administrativa.Secoes.SelectMany(static s => s.Itens).Single(static i => i.FatoCodigo == Dado).Valor!.Value;
        valor.EnumerateArray().Select(static o => o.GetProperty("codigo").GetString()).Should().Equal("2026");
        valor.EnumerateArray().Select(static o => o.GetProperty("rotulo").GetString()).Should().Equal("ENEM 2026 retificado");
    }

    [Fact]
    public async Task LeituraAdministrativa_ComDuasEdicoes_MostraCodigosERotulosNaOrdem()
    {
        await using UniPlusDbContext db = _cenario.CriarDbContext();
        ProcessoSeletivo processo = Processo(nameof(LeituraAdministrativa_ComDuasEdicoes_MostraCodigosERotulosNaOrdem));
        (Guid processoId, _) = await PublicarEDivulgarAsync(db, processo);
        string etag = await _cenario.IniciarComoFernandaAsync(db, processoId);
        (await _cenario.EnviarAsync(db, processoId, Pedido(processo, "2025", "2024"), etag, "00000905")).IsSuccess.Should().BeTrue();
        (Inscricao inscricao, _) = await _cenario.RelerAsync(processoId);

        InscricaoAdministrativaDto dto = await MontarAdministrativaAsync(db, processoId, inscricao);
        JsonElement valor = dto.Secoes.SelectMany(static s => s.Itens).Single(static i => i.FatoCodigo == Dado).Valor!.Value;
        valor.EnumerateArray().Select(static o => o.GetProperty("codigo").GetString()).Should().Equal("2025", "2024");
        valor.EnumerateArray().Select(static o => o.GetProperty("rotulo").GetString()).Should().Equal("ENEM 2025", "ENEM 2024");
    }

    private static async Task<InscricaoAdministrativaDto> MontarAdministrativaAsync(UniPlusDbContext db, Guid processoId, Inscricao inscricao)
    {
        ProcessoSeletivoRepository processos = ProcessoSeletivoRepositoryDeTeste.Criar(db);
        VersaoConfiguracao versao = (await processos.ObterVersoesAsync(processoId, CancellationToken.None))
            .Single(v => v.Id == inscricao.Formulario.VersaoFormularioId);
        EnvelopeReidratado envelope = ContextoDaVersaoFixadaResolver.Reidratar(versao, RegistroCodecs).Value!;
        PermissionRequirement requisito = PermissionRequirement.From("selecao:dados-pessoais:consultar", ClassificacaoDeProtecao.Pessoal).Value!;
        DecisaoPermitida permitida = new(requisito, null!, null!);
        DecisoesDaProjecao decisoes = new(new Dictionary<(NaturezaDoItem, ClassificacaoDeProtecao), DecisaoPermitida>
        {
            [(NaturezaDoItem.Dado, ClassificacaoDeProtecao.Pessoal)] = permitida,
        });
        ConteudoDaInscricao conteudo = new(inscricao, envelope, [], null, 1);
        return MontadorDaInscricaoAdministrativa.Montar(new ProcessoDaInscricaoDto(processoId, "Processo"), conteudo, new ProjecaoDaInscricao(decisoes, false), false);
    }

    [Fact]
    public async Task Envio_ListaVaziaObrigatoria_RecusaAusenciaEmVezDeQuantidade()
    {
        await using UniPlusDbContext db = _cenario.CriarDbContext();
        ProcessoSeletivo processo = Processo(nameof(Envio_ListaVaziaObrigatoria_RecusaAusenciaEmVezDeQuantidade), obrigatorio: true);
        (Guid processoId, _) = await PublicarEDivulgarAsync(db, processo);
        string etag = await _cenario.IniciarComoFernandaAsync(db, processoId);

        Result<ReciboDaInscricaoDto> resultado = await _cenario.EnviarAsync(db, processoId, Pedido(processo), etag, "00000904");

        resultado.Errors.Should().Contain(e => e.Field == Dado && e.Error.Code == InscricaoErrorCodes.ItemObrigatorioAusente);
        resultado.Errors.Should().NotContain(e => e.Field == Dado && e.Error.Code == InscricaoErrorCodes.QuantidadeAbaixoDoMinimo);
    }

    [Fact]
    public async Task Correcao_ComDuasEdicoes_ComprovantesMostramAVersaoFixada()
    {
        await using UniPlusDbContext db = _cenario.CriarDbContext();
        ProcessoSeletivo processo = Processo(nameof(Correcao_ComDuasEdicoes_ComprovantesMostramAVersaoFixada));
        (Guid processoId, DadosEdital dados) = await PublicarEDivulgarAsync(db, processo);
        string etag = await _cenario.IniciarComoFernandaAsync(db, processoId);
        Inscricao inscricao = await PrimeiroEnvioAsync(db, processoId, processo, etag);
        Guid versaoFixada = inscricao.Formulario.VersaoFormularioId;
        await DivulgarNovaOfertaAsync(processoId, dados);

        await CorrigirAsync(db, processoId, processo, inscricao.ETag, versaoFixada);

        await using UniPlusDbContext leitura = _cenario.CriarDbContext();
        await ConferirComprovantesAsync(leitura, inscricao.Id);
    }

    private async Task<Inscricao> PrimeiroEnvioAsync(UniPlusDbContext db, Guid processoId, ProcessoSeletivo processo, string etag)
    {
        Result<ReciboDaInscricaoDto> primeiro = await _cenario.EnviarAsync(db, processoId, Pedido(processo, "2024", "2025"), etag, "00000903");
        primeiro.IsSuccess.Should().BeTrue();
        return (await _cenario.RelerAsync(processoId)).Inscricao;
    }

    private async Task CorrigirAsync(UniPlusDbContext db, Guid processoId, ProcessoSeletivo processo, string etag, Guid versaoFixada)
    {
        Result<ReciboDaInscricaoDto> correcao = await _cenario.EnviarAsync(db, processoId, Pedido(processo, "2025", "2024"), etag, "00000903");
        correcao.IsSuccess.Should().BeTrue();
        (await _cenario.RelerAsync(processoId)).Inscricao.Formulario.VersaoFormularioId.Should().Be(versaoFixada);
    }

    private async Task DivulgarNovaOfertaAsync(Guid processoId, DadosEdital dados)
    {
        ProcessoSeletivo retificado = Processo(nameof(Correcao_ComDuasEdicoes_ComprovantesMostramAVersaoFixada));
        DefinirEdicoesDoEnem(retificado,
            [OpcaoDoDado.Criar(Dado, "2025", "Novo rótulo", 0).Value!], 1);
        await using UniPlusDbContext divulgacao = _cenario.CriarDbContext();
        await DivulgarRetificacaoAsync(divulgacao, processoId, retificado, dados);
    }

    private async Task ConferirComprovantesAsync(UniPlusDbContext db, Guid inscricaoId)
    {
        ComprovanteDaInscricaoDto antigo = await MontarAsync(db, inscricaoId, 1);
        ComprovanteDaInscricaoDto atual = await MontarAsync(db, inscricaoId, 2);
        Edicoes(antigo).Should().Equal("ENEM 2024", "ENEM 2025");
        Edicoes(atual).Should().Equal("ENEM 2025", "ENEM 2024");
    }

    private async Task<ComprovanteDaInscricaoDto> MontarAsync(UniPlusDbContext db, Guid inscricaoId, int numero)
    {
        ProcessoSeletivoRepository processos = ProcessoSeletivoRepositoryDeTeste.Criar(db);
        MontadorDoComprovante montador = new(processos, RegistroCodecs,
            new PrazoDaCorrecaoDoComprovante(new CertameDivulgadoRepository(db), processos, RegistroCodecs, Fuso(), DentroDoPeriodo),
            new CancelamentoDoComprovante(Fuso()));
        Inscricao inscricao = (await _cenario.NovoRepositorioDeInscricao(db).ObterPorIdAsync(inscricaoId))!;
        ComprovanteNaPosicao comprovante = (await _cenario.NovoRepositorioDeComprovantes(db).ObterComprovanteAsync(inscricaoId, numero))!;
        return (await montador.MontarAsync(inscricao, comprovante, CancellationToken.None)).Value!;
    }

    private static string?[] Edicoes(ComprovanteDaInscricaoDto comprovante) =>
        [.. comprovante.Formulario.Secoes.SelectMany(static s => s.Itens).Single(static i => i.Rotulo == "Edições do ENEM")
            .Valor!.Value.EnumerateArray().Select(static o => o.GetProperty("rotulo").GetString())];

    private static ProcessoSeletivo Processo(string nome, bool obrigatorio = false, bool ocultavel = false)
    {
        FatoColetado campo = FatoColetadoDeTeste.Coletando(Dado, 2).DoTipo(TipoDeCampo.EscolhaMultipla)
            .ComRotulo("Edições do ENEM").ComObrigatoriedade(obrigatorio ? Obrigatoriedade.Sempre : Obrigatoriedade.Nunca)
            .ExibidoQuando(ocultavel ? Clausulas([("INFORMAR_ENEM", true)]) : null)
            .ComOrigem(OrigemValoresColeta.OpcoesDoProcesso).NaSecao(FormularioDeTeste.Secao).Construir();
        FatoColetado controle = FatoColetadoDeTeste.Coletando("INFORMAR_ENEM", 1).NaSecao(FormularioDeTeste.Secao).Construir();
        ProcessoSeletivo processo = NovoProcessoDeInscricao(nome, camposAdicionais: ocultavel ? [controle, campo] : [campo],
            grupoAreaEnem: ("SAUDE_E_BIOLOGICAS", "Saúde e Biológicas"));
        DefinirClassificacaoEnem(processo);
        DefinirEdicoesDoEnem(processo,
            [OpcaoDoDado.Criar(Dado, "2024", "ENEM 2024", 0).Value!, OpcaoDoDado.Criar(Dado, "2025", "ENEM 2025", 1).Value!,
             OpcaoDoDado.Criar(Dado, "2027", "ENEM 2027", 2).Value!], 3);
        return processo;
    }

    private static void DefinirEdicoesDoEnem(ProcessoSeletivo processo, IReadOnlyList<OpcaoDoDado> opcoes, int quantidadeMaxima) =>
        processo.DefinirOpcoesDoDado(Dado, opcoes, quantidadeMinimaDeEscolhas: null, quantidadeMaximaDeEscolhas: quantidadeMaxima,
            new DadoDoCatalogoParaOpcoes(OpcoesVemDoProcesso: true, AceitaVariosValores: true, []), CatalogoDeLeiautesDoInep.Padrao)
            .IsSuccess.Should().BeTrue();

    private static void DefinirClassificacaoEnem(ProcessoSeletivo processo) =>
        processo.DefinirClassificacao(ConfiguracaoClassificacao.Criar(new DeclaracaoDaClassificacao
        {
            RegraCalculo = ReferenciaRegra.De(RegraDeCalculoDaNota.MediaPonderada.Codigo(), "v1", new string('b', 64)),
            RegraArredondamento = ReferenciaRegra.De(RegraDeArredondamentoDaNota.Truncar.Codigo(), "v1", new string('c', 64)),
            CasasArredondamento = 2,
            RegraOrdemAlocacao = ReferenciaRegra.De(RegraDeOrdemDeAlocacao.PrimeiraOpcaoPrioritaria.Codigo(), "v1", new string('d', 64)),
            BaseadoEmEnem = true,
            ResolucaoPesoAreaEnem = QuadroPesoAreaEnemDeTeste.Resolucao,
            QuadroPesoAreaEnem = QuadroPesoAreaEnemDeTeste.Completo(),
            EscalaNotaFinal = 100m,
        }).Value!).IsSuccess.Should().BeTrue();

    private static InscricaoRequest Pedido(ProcessoSeletivo processo, params string[] edicoes) =>
        PedidoDeEnvio(processo, new Dictionary<string, JsonElement> { [Dado] = JsonSerializer.SerializeToElement(edicoes) });
}
