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
    private readonly ICifradorDoParecer _cifrador = Substitute.For<ICifradorDoParecer>();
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

    private Task<Result<PedidosDeReenvioDaConvocacaoDto>> LerAsync() => ListarPedidosDeReenvioDaConvocacaoQueryHandler.Handle(
        new(_cenario.ProcessoId, _cenario.ConvocacaoId), _cenario.Acesso(), _cenario.Entregues(), new(_motivos, _cifrador),
        _cenario.Usuario, new RelogioDoEnvio(new RelogioFixo(_cenario.Agora), DivulgacaoDeTeste.Fuso()), CancellationToken.None);

    private void Concluir(bool parecer, string? reenviada)
    {
        ComprovanteInscricao conferido = Enviado(Antes, CenarioDoRascunhoDaConvocacao.Inicio.AddDays(-20));
        DesignacaoNaBanca designacao = DesignacaoNaBanca.Criar(Guid.CreateVersion7(), new PessoaDaBanca("emissor-de-teste", "avaliadora"),
            TitularidadeNaBanca.Titular, FuncaoNaBanca.Integrante, CenarioDoRascunhoDaConvocacao.Inicio);
        ItemCifradoDoPedido item = new(Guid.CreateVersion7(), new(null, CenarioDoRascunhoDaConvocacao.Dado, null),
            ConteudoCifradoDoParecer.Reidratar([1]));
        ConclusaoCifrada cifrada = new(Guid.CreateVersion7(), ConteudoCifradoDasMarcacoes.Reidratar([2]),
            parecer ? ConteudoCifradoDoParecer.Reidratar([3]) : null,
            [new(CenarioDoRascunhoDaConvocacao.Formulario, null, [item])]);
        ConclusaoDaPreAnalise conclusao = Assumida(designacao)
            .ConcluirPreAnalise(designacao, cifrada, [conferido.Id], CenarioDoRascunhoDaConvocacao.Inicio.AddHours(1)).Value!;
        Registrar(conclusao, reenviada is null
            ? [conferido]
            : [conferido, Enviado(reenviada, CenarioDoRascunhoDaConvocacao.Inicio.AddHours(2), _cenario.ConvocacaoId)]);
    }

    private AvaliacaoDaConvocacao Assumida(DesignacaoNaBanca designacao)
    {
        AvaliacaoDaConvocacao avaliacao = AvaliacaoDaConvocacao.Do(EncaminhamentoDaConvocacao.Criar(
            new(Guid.CreateVersion7(), NumeroDaChamada.Criar(1).Value!, Guid.CreateVersion7(), Guid.CreateVersion7()),
            new(_cenario.ConvocacaoId, _cenario.InscricaoId, "AC"), _banca.Id, _banca.Id, CenarioDoRascunhoDaConvocacao.Inicio));
        avaliacao.Assumir(designacao, CenarioDoRascunhoDaConvocacao.Inicio);
        return avaliacao;
    }

    private void Registrar(ConclusaoDaPreAnalise conclusao, IReadOnlyList<ComprovanteInscricao> emitidos)
    {
        _cenario.Avaliacoes.ListarConclusoesDaConvocacaoAsync(_cenario.InscricaoId, _cenario.ConvocacaoId, Arg.Any<CancellationToken>())
            .Returns([new ConclusaoDaConvocacao(conclusao, _banca.Id)]);
        _cenario.Comprovantes.ListarComRespostasAsync(_cenario.InscricaoId, Arg.Any<CancellationToken>()).Returns(emitidos);
        _cifrador.DecifrarItemDoPedidoAsync(default, default!, default)
            .ReturnsForAnyArgs(chamada => new ConteudoDoItemDoPedido(chamada.Arg<Guid>(), _motivo, "Envie de novo."));
        _cifrador.DecifrarParecerPreliminarAsync(default, default!, default)
            .ReturnsForAnyArgs(new ConteudoDoParecerPreliminar(conclusao.Id, _motivo, "Falta a assinatura."));
    }

    private Guid OferecerMotivo()
    {
        MotivoDeDecisao origem = MotivoDeDecisao.Criar(new(
            TipoMotivoDeDecisao.AnaliseDocumental.Codigo(), "DOCUMENTO_ILEGIVEL", "Documento ilegível", null, SentidoDoMotivo.Desfavoravel)).Value!;
        _motivos.ListarDaVersaoPublicadaAsync(default, default, default).ReturnsForAnyArgs(
            [MotivoDeDecisaoDoProcesso.Copiar(_cenario.ProcessoId, LugarDaDecisao.DaEtapa(Guid.CreateVersion7()), origem, 1, null)]);
        return origem.Id;
    }

    private ComprovanteInscricao Enviado(string profissao, DateTimeOffset instante, Guid? convocacaoId = null)
    {
        PreenchimentoDoCandidato preenchimento = PreenchimentoDoCandidato.Criar(
            OpcoesDeCursoDaInscricao.Reidratar(null, null),
            new Dictionary<string, JsonElement> { [CenarioDoRascunhoDaConvocacao.Dado] = JsonSerializer.SerializeToElement(profissao) },
            new Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>>(), []);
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
