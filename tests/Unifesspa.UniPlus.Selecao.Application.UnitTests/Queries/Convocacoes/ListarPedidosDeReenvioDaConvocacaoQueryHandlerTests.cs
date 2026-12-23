namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries.Convocacoes;

using System.Text;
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
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.PreAnalise;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.CadastroDeReserva;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class ListarPedidosDeReenvioDaConvocacaoQueryHandlerTests
{
    private const string Antes = "agricultora";

    private readonly BancaDaEtapa _banca = BancasDaChamadaDeTeste.Banca("pre_analise", TipoDeBanca.Entrevista);
    private readonly IMotivoDeDecisaoDoProcessoRepository _motivos = Substitute.For<IMotivoDeDecisaoDoProcessoRepository>();
    private readonly CenarioDoRascunhoDaConvocacao _cenario;
    private readonly Guid _motivo;

    public ListarPedidosDeReenvioDaConvocacaoQueryHandlerTests()
    {
        _cenario = new CenarioDoRascunhoDaConvocacao(ComAEtapaDaBanca(CenarioDoRascunhoDaConvocacao.EnvelopeDoFormulario()));
        _cenario.ConvocacaoPedida = _cenario.ConvocacaoId;
        _motivo = OferecerMotivo();
    }

    [Fact]
    public async Task Handle_SemConclusaoDaPreAnalise_DevolveAsListasVazias()
    {
        PedidosDeReenvioDaConvocacaoDto lidos = (await LerAsync()).Value!;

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

        ItemPedidoDaPessoaDto item = (await LerAsync()).Value!.Pedidos.Should().ContainSingle().Which.Itens.Should().ContainSingle().Which;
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

        ParecerPreliminarEntregueDto parecer = (await LerAsync()).Value!.PareceresPreliminares.Should().ContainSingle().Which;
        ConvocacaoDaInscricaoDto resumo = (await _cenario.ListarAsync()).Value!.Should().ContainSingle().Which;

        (parecer.EtapaNome, parecer.Motivo.Codigo, parecer.Texto).Should().Be(("Etapa 1", "DOCUMENTO_ILEGIVEL", "Falta a assinatura."));
        resumo.TemParecerPreliminar.Should().BeTrue();
    }

    [Fact]
    public async Task Handle_ItemPedidoDeNovoNaReabertura_OPedidoAnteriorSaiComoSubstituido()
    {
        ConcluirDuasVezes();

        PedidosDeReenvioDaConvocacaoDto lidos = (await LerAsync()).Value!;

        lidos.Pedidos.SelectMany(static pedido => pedido.Itens).Select(static item => item.Situacao.Codigo)
            .Should().BeEquivalentTo(["SUBSTITUIDO_POR_NOVO_PEDIDO", "ABERTO"]);
    }

    [Fact]
    public async Task Handle_DoisPedidosDoMesmoFormularioComEnvioPosterior_LeAsRespostasUmaVez()
    {
        ConcluirDuasVezes(reenviada: "professora");

        PedidosDeReenvioDaConvocacaoDto lidos = (await LerAsync()).Value!;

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

        await LerAsync();

        await _cenario.Preenchimentos.DidNotReceiveWithAnyArgs().ObterConteudoAsync(default, default!, default, default);
    }

    private void ConcluirDuasVezes(string? reenviada = null)
    {
        ComprovanteInscricao conferido = Enviado(Antes, CenarioDoRascunhoDaConvocacao.Inicio.AddDays(-20));
        DesignacaoNaBanca designacao = Avaliadora();
        AvaliacaoDaConvocacao avaliacao = Assumida(designacao);
        ConclusaoDaPreAnalise primeira = avaliacao.ConcluirPreAnalise(
            designacao, Cifrada(parecer: false), [conferido.Id], null, CenarioDoRascunhoDaConvocacao.Inicio.AddHours(1)).Value!;
        avaliacao.Reabrir(designacao, primeira, CenarioDoRascunhoDaConvocacao.Inicio.AddHours(2));
        ConclusaoDaPreAnalise segunda = avaliacao.ConcluirPreAnalise(
            designacao, Cifrada(parecer: false), [conferido.Id], primeira, CenarioDoRascunhoDaConvocacao.Inicio.AddHours(3)).Value!;
        RegistrarComOReenvio(conferido, reenviada, primeira, segunda);
    }

    private static DesignacaoNaBanca Avaliadora() => DesignacaoNaBanca.Criar(Guid.CreateVersion7(),
        new PessoaDaBanca("emissor-de-teste", "avaliadora"), TitularidadeNaBanca.Titular, FuncaoNaBanca.Integrante,
        CenarioDoRascunhoDaConvocacao.Inicio);

    private Task<Result<PedidosDeReenvioDaConvocacaoDto>> LerAsync() => ListarPedidosDeReenvioDaConvocacaoQueryHandler.Handle(
        new(_cenario.ProcessoId, _cenario.ConvocacaoId), _cenario.Acesso(), _cenario.Entregues(), new(_motivos, _cenario.Cifrador),
        _cenario.Usuario, new RelogioDoEnvio(new RelogioFixo(_cenario.Agora), DivulgacaoDeTeste.Fuso()), CancellationToken.None);

    private void Concluir(bool parecer, string? reenviada)
    {
        ComprovanteInscricao conferido = Enviado(Antes, CenarioDoRascunhoDaConvocacao.Inicio.AddDays(-20));
        DesignacaoNaBanca designacao = Avaliadora();
        ConclusaoDaPreAnalise conclusao = Assumida(designacao)
            .ConcluirPreAnalise(designacao, Cifrada(parecer), [conferido.Id], null, CenarioDoRascunhoDaConvocacao.Inicio.AddHours(1)).Value!;
        RegistrarComOReenvio(conferido, reenviada, conclusao);
    }

    private void RegistrarComOReenvio(ComprovanteInscricao conferido, string? reenviada, params ConclusaoDaPreAnalise[] conclusoes)
    {
        if (reenviada is null)
        {
            Registrar([conferido], conclusoes);
            return;
        }

        _cenario.Preenchimentos.ObterConteudoAsync(default, default!, default, default).ReturnsForAnyArgs(Preenchimento(reenviada));
        Registrar([conferido, Enviado(reenviada, CenarioDoRascunhoDaConvocacao.Inicio.AddHours(4), _cenario.ConvocacaoId)], conclusoes);
    }

    private static ConclusaoCifrada Cifrada(bool parecer)
    {
        ItemCifradoDoPedido item = new(Guid.CreateVersion7(), new(null, CenarioDoRascunhoDaConvocacao.Dado, null),
            ConteudoCifradoDoParecer.Reidratar([1]), Resumo(JsonSerializer.SerializeToElement(Antes).GetRawText()));
        return new(Guid.CreateVersion7(), ConteudoCifradoDasMarcacoes.Reidratar([2]),
            parecer ? ConteudoCifradoDoParecer.Reidratar([3]) : null,
            [new(CenarioDoRascunhoDaConvocacao.Formulario, null, [item])], []);
    }

    private AvaliacaoDaConvocacao Assumida(DesignacaoNaBanca designacao)
    {
        AvaliacaoDaConvocacao avaliacao = AvaliacaoDaConvocacao.Do(EncaminhamentoDaConvocacao.Criar(
            new(Guid.CreateVersion7(), NumeroDaChamada.Criar(1).Value!, Guid.CreateVersion7(), Guid.CreateVersion7()),
            new(_cenario.ConvocacaoId, _cenario.InscricaoId, "AC"), _banca.Id, _banca.Id, CenarioDoRascunhoDaConvocacao.Inicio));
        avaliacao.Assumir(designacao, CenarioDoRascunhoDaConvocacao.Inicio);
        return avaliacao;
    }

    private void Registrar(IReadOnlyList<ComprovanteInscricao> emitidos, params ConclusaoDaPreAnalise[] conclusoes)
    {
        _cenario.Avaliacoes.ListarConclusoesDaConvocacaoAsync(_cenario.InscricaoId, _cenario.ConvocacaoId, Arg.Any<CancellationToken>())
            .Returns([.. conclusoes.Select(conclusao => new ConclusaoDaConvocacao(conclusao, _banca.Id))]);
        _cenario.Comprovantes.ListarDaInscricaoAsync(_cenario.InscricaoId, Arg.Any<CancellationToken>()).Returns(emitidos);
        _cenario.Cifrador.ResumirAsync(default, default, default).ReturnsForAnyArgs(chamada => Resumo(chamada.ArgAt<string?>(1)));
        _cenario.Cifrador.DecifrarItemDoPedidoAsync(default, default!, default)
            .ReturnsForAnyArgs(chamada => new ConteudoDoItemDoPedido(chamada.Arg<Guid>(), _motivo, "Envie de novo."));
        _cenario.Cifrador.DecifrarParecerPreliminarAsync(default, default!, default)
            .ReturnsForAnyArgs(new ConteudoDoParecerPreliminar(conclusoes[^1].Id, _motivo, "Falta a assinatura."));
    }

    private Guid OferecerMotivo()
    {
        MotivoDeDecisao origem = MotivoDeDecisao.Criar(new(
            TipoMotivoDeDecisao.AnaliseDocumental.Codigo(), "DOCUMENTO_ILEGIVEL", "Documento ilegível", null, SentidoDoMotivo.Desfavoravel)).Value!;
        _motivos.ListarDaVersaoPublicadaAsync(default, default, default).ReturnsForAnyArgs(
            [MotivoDeDecisaoDoProcesso.Copiar(_cenario.ProcessoId, LugarDaDecisao.DaEtapa(Guid.CreateVersion7()), origem, 1, null)]);
        return origem.Id;
    }

    private static byte[] Resumo(string? conteudo) => Encoding.UTF8.GetBytes(conteudo ?? string.Empty);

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

    private EnvelopeReidratado ComAEtapaDaBanca(EnvelopeReidratado lido)
    {
        ConfiguracaoPublicada versao = lido.Configuracao;
        AvaliacaoDeclarada avaliacao = new(
            [BancasDaChamadaDeTeste.Etapa(1, null, _banca)], versao.Avaliacao.CriteriosDesempate, versao.Avaliacao.Classificacao);
        return new(
            new ConfiguracaoPublicada(versao.Cronograma, avaliacao, versao.Vagas, versao.Exigencias, versao.Coleta,
                versao.DivulgacaoETaxa, versao.IdentificadorLegivel),
            lido.Dados, lido.HashDocumento, lido.FusoHorario, lido.Retificacao, lido.Conformidade, lido.DadosDeCatalogo);
    }
}
