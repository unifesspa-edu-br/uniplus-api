namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries.Convocacoes;

using System.Text.Json;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Queries.Convocacoes;
using Unifesspa.UniPlus.Selecao.Application.Services.Inscricoes;
using Unifesspa.UniPlus.Selecao.Application.Services.PreAnalise;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.PreAnalise;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.CadastroDeReserva;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries.Convocacoes.ApoioDosPedidosDeReenvio;

public sealed class ListarPedidosDeReenvioDaConvocacaoQueryHandlerTests
{
    private const string Antes = "agricultora";

    private readonly BancaDaEtapa _banca = BancasDaChamadaDeTeste.Banca("pre_analise", TipoDeBanca.Entrevista);
    private readonly IMotivoDeDecisaoDoProcessoRepository _motivos = Substitute.For<IMotivoDeDecisaoDoProcessoRepository>();
    private readonly CenarioDoRascunhoDaConvocacao _cenario;
    private readonly Guid _motivo;

    public ListarPedidosDeReenvioDaConvocacaoQueryHandlerTests()
    {
        _cenario = new CenarioDoRascunhoDaConvocacao(ComAEtapaDaBanca(CenarioDoRascunhoDaConvocacao.EnvelopeDoFormulario(), _banca));
        _cenario.ConvocacaoPedida = _cenario.ConvocacaoId;
        _motivo = OferecerMotivo();
    }

    [Fact]
    public async Task Handle_ConvocacaoQueNaoEDaPessoa_NaoEncontradaSemLerOsPedidos()
    {
        Concluir(parecer: false, reenviada: null);

        Result<PedidosDeReenvioDaConvocacaoDto> resultado = await LerAsync(_cenario, _motivos, Guid.CreateVersion7());

        resultado.IsFailure.Should().BeTrue();
        resultado.Error!.Code.Should().Be(PreenchimentoDaConvocacaoErrorCodes.ConvocacaoNaoEncontrada);
        await _cenario.Avaliacoes.DidNotReceiveWithAnyArgs().ListarConclusoesDaConvocacaoAsync(default, default, default);
    }

    [Fact]
    public async Task Handle_SemConclusaoDaPreAnalise_DevolveAsListasVazias()
    {
        PedidosDeReenvioDaConvocacaoDto lidos = (await LerAsync(_cenario, _motivos)).Value!;

        lidos.Pedidos.Should().BeEmpty();
        lidos.PareceresPreliminares.Should().BeEmpty();
    }

    [Theory]
    [InlineData(null, "ABERTO", 1)]
    [InlineData(Antes, "ABERTO", 1)]
    [InlineData("professora", "ALTERADO_NO_FORMULARIO", 0)]
    public async Task Handle_PedidoRegistrado_DizOMotivoEASituacaoEContaNoResumo(string? reenviada, string situacao, int aReenviar)
    {
        Concluir(parecer: false, reenviada);

        ItemPedidoDaPessoaDto item = (await LerAsync(_cenario, _motivos)).Value!.Pedidos.Should().ContainSingle().Which.Itens.Should().ContainSingle().Which;
        ConvocacaoDaInscricaoDto resumo = (await _cenario.ListarAsync()).Value!.Should().ContainSingle().Which;

        (item.Dado!.Codigo, item.Motivo!.Codigo, item.Explicacao, item.Situacao.Codigo)
            .Should().Be((CenarioDoRascunhoDaConvocacao.Dado, "DOCUMENTO_ILEGIVEL", "Envie de novo.", situacao));
        item.Nome.Should().NotBeNullOrWhiteSpace();
        (resumo.TemParecerPreliminar, resumo.Formularios[0].ItensComPedidoDeReenvio, resumo.Formularios[0].ItensAReenviar)
            .Should().Be((false, 1, aReenviar));
    }

    [Fact]
    public async Task Handle_ParecerPreliminar_DizAEtapaEOMotivoSemQuemEscreveu()
    {
        Concluir(parecer: true, reenviada: null);

        ParecerPreliminarEntregueDto parecer = (await LerAsync(_cenario, _motivos)).Value!.PareceresPreliminares.Should().ContainSingle().Which;
        ConvocacaoDaInscricaoDto resumo = (await _cenario.ListarAsync()).Value!.Should().ContainSingle().Which;

        (parecer.EtapaNome, parecer.Motivo.Codigo, parecer.Texto).Should().Be(("Etapa 1", "DOCUMENTO_ILEGIVEL", "Falta a assinatura."));
        resumo.TemParecerPreliminar.Should().BeTrue();
    }

    [Fact]
    public async Task Handle_NovaConclusaoComOutroParecer_MostraSoONovo()
    {
        ConcluirDuasVezes(primeiroParecer: true, segundoParecer: true);

        ParecerPreliminarEntregueDto parecer = (await LerAsync(_cenario, _motivos)).Value!.PareceresPreliminares.Should().ContainSingle().Which;

        (parecer.Texto, parecer.ConcluidaEm).Should().Be(("Documento conferido.", CenarioDoRascunhoDaConvocacao.Inicio.AddHours(3)));
    }

    [Fact]
    public async Task Handle_NovaConclusaoSemParecer_NaoMostraOAnterior()
    {
        ConcluirDuasVezes(primeiroParecer: true);

        PedidosDeReenvioDaConvocacaoDto lidos = (await LerAsync(_cenario, _motivos)).Value!;
        ConvocacaoDaInscricaoDto resumo = (await _cenario.ListarAsync()).Value!.Should().ContainSingle().Which;

        lidos.PareceresPreliminares.Should().BeEmpty();
        resumo.TemParecerPreliminar.Should().BeFalse();
    }

    [Fact]
    public async Task Handle_ItemPedidoDeNovoNaReabertura_OPedidoAnteriorSaiComoSubstituido()
    {
        ConcluirDuasVezes();

        PedidosDeReenvioDaConvocacaoDto lidos = (await LerAsync(_cenario, _motivos)).Value!;

        lidos.Pedidos.SelectMany(static pedido => pedido.Itens).Select(static item => item.Situacao.Codigo)
            .Should().BeEquivalentTo(["SUBSTITUIDO_POR_NOVO_PEDIDO", "ABERTO"]);
    }

    [Fact]
    public async Task Handle_DoisPedidosDoMesmoFormularioComEnvioPosterior_LeAsRespostasUmaVez()
    {
        ConcluirDuasVezes(reenviada: "professora");

        PedidosDeReenvioDaConvocacaoDto lidos = (await LerAsync(_cenario, _motivos)).Value!;

        lidos.Pedidos.SelectMany(static pedido => pedido.Itens).Select(static item => item.Situacao.Codigo)
            .Should().BeEquivalentTo(["SUBSTITUIDO_POR_NOVO_PEDIDO", "ALTERADO_NO_FORMULARIO"]);
        await _cenario.Preenchimentos.Received(1).ObterConteudoAsync(_cenario.InscricaoId,
            Arg.Is<IReadOnlyCollection<string>>(codigos => codigos.SequenceEqual(new[] { CenarioDoRascunhoDaConvocacao.Formulario })),
            _cenario.ConvocacaoId, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_SemEnvioPosterior_NaoLeAsRespostas()
    {
        ConcluirDuasVezes();

        await LerAsync(_cenario, _motivos);

        await _cenario.Preenchimentos.DidNotReceiveWithAnyArgs().ObterConteudoAsync(default, default!, default, default);
    }

    private void ConcluirDuasVezes(string? reenviada = null, bool primeiroParecer = false, bool segundoParecer = false)
    {
        ComprovanteInscricao conferido = Enviado(Antes, CenarioDoRascunhoDaConvocacao.Inicio.AddDays(-20));
        DesignacaoNaBanca designacao = Avaliadora();
        AvaliacaoDaConvocacao avaliacao = Assumida(_cenario, _banca, designacao);
        ConclusaoDaPreAnalise primeira = avaliacao.ConcluirPreAnalise(
            designacao, Cifrada(primeiroParecer), [conferido.Id], null, CenarioDoRascunhoDaConvocacao.Inicio.AddHours(1)).Value!;
        avaliacao.Reabrir(designacao, primeira, CenarioDoRascunhoDaConvocacao.Inicio.AddHours(2));
        ConclusaoDaPreAnalise segunda = avaliacao.ConcluirPreAnalise(
            designacao, Cifrada(segundoParecer), [conferido.Id], primeira, CenarioDoRascunhoDaConvocacao.Inicio.AddHours(3)).Value!;
        RegistrarComOReenvio(conferido, reenviada, primeira, segunda);
    }

    private void Concluir(bool parecer, string? reenviada)
    {
        ComprovanteInscricao conferido = Enviado(Antes, CenarioDoRascunhoDaConvocacao.Inicio.AddDays(-20));
        DesignacaoNaBanca designacao = Avaliadora();
        ConclusaoDaPreAnalise conclusao = Assumida(_cenario, _banca, designacao)
            .ConcluirPreAnalise(designacao, Cifrada(parecer), [conferido.Id], null, CenarioDoRascunhoDaConvocacao.Inicio.AddHours(1)).Value!;
        RegistrarComOReenvio(conferido, reenviada, conclusao);
    }

    private void RegistrarComOReenvio(ComprovanteInscricao conferido, string? reenviada, params ConclusaoDaPreAnalise[] conclusoes)
    {
        if (reenviada is null)
        {
            Registrar(_cenario, _banca, _motivo, [conferido], conclusoes);
            return;
        }

        _cenario.Preenchimentos.ObterConteudoAsync(default, default!, default, default).ReturnsForAnyArgs(Preenchimento(reenviada));
        Registrar(_cenario, _banca, _motivo,
            [conferido, Enviado(reenviada, CenarioDoRascunhoDaConvocacao.Inicio.AddHours(4), _cenario.ConvocacaoId)], conclusoes);
    }

    private static ConclusaoCifrada Cifrada(bool parecer)
    {
        ItemCifradoDoPedido item = new(Guid.CreateVersion7(), new(null, CenarioDoRascunhoDaConvocacao.Dado, null),
            ConteudoCifradoDoParecer.Reidratar([1]), Resumo(JsonSerializer.SerializeToElement(Antes).GetRawText()));
        return new(Guid.CreateVersion7(), ConteudoCifradoDasMarcacoes.Reidratar([2]),
            parecer ? ConteudoCifradoDoParecer.Reidratar([3]) : null,
            [new(CenarioDoRascunhoDaConvocacao.Formulario, null, [item])], []);
    }

    private Guid OferecerMotivo()
    {
        MotivoDeDecisao origem = MotivoDeDecisao.Criar(new(
            TipoMotivoDeDecisao.AnaliseDocumental.Codigo(), "DOCUMENTO_ILEGIVEL", "Documento ilegível", null, SentidoDoMotivo.Desfavoravel)).Value!;
        _motivos.ListarDaVersaoPublicadaAsync(default, default, default).ReturnsForAnyArgs(
            [MotivoDeDecisaoDoProcesso.Copiar(_cenario.ProcessoId, LugarDaDecisao.DaEtapa(Guid.CreateVersion7()), origem, 1, null)]);
        return origem.Id;
    }

    private static PreenchimentoDoCandidato Preenchimento(string profissao) => PreenchimentoDoCandidato.Criar(
        OpcoesDeCursoDaInscricao.Reidratar(null, null),
        new Dictionary<string, JsonElement> { [CenarioDoRascunhoDaConvocacao.Dado] = JsonSerializer.SerializeToElement(profissao) },
        new Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>>(), []);

    private ComprovanteInscricao Enviado(string profissao, DateTimeOffset instante, Guid? convocacaoId = null)
    {
        PreenchimentoDoCandidato preenchimento = Preenchimento(profissao);
        return convocacaoId is { } convocacao
            ? ComprovanteInscricao.EmitirDaConvocacao(_cenario.InscricaoId, "000123", instante, preenchimento,
                new Dictionary<string, JsonElement>(), [], new(convocacao, CenarioDoRascunhoDaConvocacao.Formulario,
                    Guid.CreateVersion7(), new("LB_EP", "Baixa renda e escola pública"), null))
            : ComprovanteInscricao.Emitir(_cenario.InscricaoId, "000123", instante, preenchimento,
                new Dictionary<string, JsonElement>(), [], ModalidadesDoEnvio.DoComprovante(null, null));
    }

}
