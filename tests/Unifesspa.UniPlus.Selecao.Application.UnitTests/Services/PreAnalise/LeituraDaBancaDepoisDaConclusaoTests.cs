namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.PreAnalise;

using System.Text.Json;

using AwesomeAssertions;

using NSubstitute;
using NSubstitute.ExceptionExtensions;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Ingresso.Contracts;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Commands.AnaliseDosCadastros;
using Unifesspa.UniPlus.Selecao.Application.Commands.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.DTOs.AnaliseDosCadastros;
using Unifesspa.UniPlus.Selecao.Application.DTOs.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.AnaliseDosCadastros;
using Unifesspa.UniPlus.Selecao.Application.Services.AtribuicaoDosCadastros;
using Unifesspa.UniPlus.Selecao.Application.Services.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.Convocacoes;
using Unifesspa.UniPlus.Selecao.Application.Services.MarcacoesDaConferencia;
using Unifesspa.UniPlus.Selecao.Application.Services.PreAnalise;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.AnaliseDosCadastros;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.PreAnalise;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class LeituraDaBancaDepoisDaConclusaoTests
{
    private const string Formulario = "HABILITACAO";
    private const string NomeDaMae = "NOME_DA_MAE";

    private readonly BancaDaEtapa _banca = BancaDePreAnaliseDeTeste.Criar();
    private readonly CenarioDoParecerDeTeste _cenario;
    private readonly IConvocacaoReader _convocacoes = Substitute.For<IConvocacaoReader>();
    private readonly IProcessoSeletivoRepository _processos = Substitute.For<IProcessoSeletivoRepository>();
    private readonly IRegistroCodecsEnvelope _codecs = Substitute.For<IRegistroCodecsEnvelope>();
    private readonly IMotivoDeDecisaoDoProcessoRepository _motivos = Substitute.For<IMotivoDeDecisaoDoProcessoRepository>();
    private readonly Guid _motivo;

    public LeituraDaBancaDepoisDaConclusaoTests()
    {
        _cenario = new(_banca);
        PublicarFormulario();
        _motivo = OferecerMotivo();
    }

    [Fact]
    public async Task Abrir_AntesDeConcluir_PodeConcluirENaoMostraPedido()
    {
        CadastroAbertoDto aberto = await LerAsync(_cenario.Designacao.Id);

        aberto.PreAnalise!.PodeConcluir.Should().BeTrue();
        aberto.PreAnalise.ConcluidaEm.Should().BeNull();
        aberto.PareceresPreliminares.Should().BeNull();
        aberto.DadosDeclarados[0].Itens[0].PedidosDeReenvio.Should().BeNull();
    }

    [Fact]
    public async Task Abrir_DepoisDeConcluir_MostraOPedidoNoDadoOParecerEImpedeNovaConclusao()
    {
        Concluir();

        CadastroAbertoDto aberto = await LerAsync(_cenario.Designacao.Id);

        (aberto.PreAnalise!.ConcluidaEm, aberto.PreAnalise.TemReenvioParaRever, aberto.PreAnalise.PodeConcluir)
            .Should().Be((CenarioDoParecerDeTeste.Instante, false, false));
        aberto.PreAnalise.ImpedimentosDaConclusao.Select(static impedimento => impedimento.Codigo)
            .Should().Equal(Domain.Errors.PreAnaliseErrorCodes.JaConcluida);
        PedidoDeReenvioDoItemDto pedido = aberto.DadosDeclarados[0].Itens[0].PedidosDeReenvio!.Should().ContainSingle().Which;
        (pedido.Motivo.Codigo, pedido.Explicacao, pedido.Situacao.Codigo).Should().Be(("M2", "Envie de novo.", "ABERTO"));
        aberto.PareceresPreliminares.Should().ContainSingle().Which.Texto.Should().Be("Falta a assinatura.");
    }

    [Fact]
    public async Task Abrir_ConclusaoDeOutraPreAnalise_NaoMostraNemDecifraOQueElaEscreveu()
    {
        Concluir(bancaId: Guid.CreateVersion7());

        CadastroAbertoDto aberto = await LerAsync(_cenario.Designacao.Id);

        aberto.PareceresPreliminares.Should().BeNull();
        aberto.DadosDeclarados[0].Itens[0].PedidosDeReenvio.Should().BeNull();
        await _cenario.Cifrador.DidNotReceiveWithAnyArgs().DecifrarParecerPreliminarAsync(default, default!, default);
        await _cenario.Cifrador.DidNotReceiveWithAnyArgs().DecifrarItemDoPedidoAsync(default, default!, default);
    }

    [Fact]
    public async Task Abrir_NaBancaEncerrada_ImpedeReabrirSoPeloEncerramento()
    {
        Concluir();
        _cenario.EncerrarABanca();

        CadastroAbertoDto aberto = await LerAsync(_cenario.Designacao.Id);

        aberto.PreAnalise!.PodeReabrir.Should().BeFalse();
        aberto.PreAnalise.ImpedimentosDaReabertura.Select(static impedimento => impedimento.Codigo)
            .Should().Equal(Domain.Errors.CadastroDaBancaErrorCodes.BancaEncerrada);
    }

    [Fact]
    public async Task Abrir_PorQuemNaoTemOCadastro_ImpedeConcluir()
    {
        CadastroAbertoDto aberto = await LerAsync(Guid.CreateVersion7());

        aberto.PreAnalise!.PodeConcluir.Should().BeFalse();
    }

    [Fact]
    public async Task ParaABancaAsync_PedidoDeFamiliar_NaoMostraNomeNemReleComprovante()
    {
        ComprovanteInscricao comprovante = ComprovanteDaFamilia();
        EntregaDaPreAnalise entrega = PedidoDaFamilia(comprovante);
        IComprovanteDaInscricaoRepository comprovantes = Substitute.For<IComprovanteDaInscricaoRepository>();
        MontagemDosPedidosDaPessoa montagem = new(_motivos, _cenario.Cifrador, comprovantes);
        VersaoConfiguracao versao = DivulgacaoDeTeste.VersaoSemReferenciaTemporal(_cenario.Encaminhamento.ProcessoSeletivoId);
        ConvocacaoDaPessoa convocacao = new(null!, new(versao, null!), []);

        PedidosEntreguesNaLeituraDaBanca resultado = await montagem.ParaABancaAsync(
            _cenario.Encaminhamento.ProcessoSeletivoId, convocacao, entrega, CancellationToken.None);

        PedidoDeReenvioDoItemDto pedido = resultado.PorItem.Single().Single();
        pedido.Explicacao.Should().Be("Envie de novo.");
        JsonSerializer.Serialize(pedido).Should().NotContain("Marina Exemplo");
        await comprovantes.DidNotReceiveWithAnyArgs().ObterPorIdAsync(default, default, default);
    }

    private ComprovanteInscricao ComprovanteDaFamilia()
    {
        Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>> grupos = new()
        {
            ["FAMILIA"] = [new("pessoa", new Dictionary<string, JsonElement>
                { ["NOME_MEMBRO_FAMILIA"] = JsonSerializer.SerializeToElement("Marina Exemplo") })],
        };
        PreenchimentoDoCandidato preenchimento = PreenchimentoDoCandidato.Criar(
            OpcoesDeCursoDaInscricao.Reidratar(null, null), new Dictionary<string, JsonElement>(), grupos, []);
        return ComprovanteInscricao.Emitir(_cenario.Encaminhamento.InscricaoId, "000123", CenarioDoParecerDeTeste.Instante,
            preenchimento, new Dictionary<string, JsonElement>(), [], ModalidadesDoEnvio.DoComprovante(null, null));
    }

    private EntregaDaPreAnalise PedidoDaFamilia(ComprovanteInscricao comprovante)
    {
        ItemCifradoDoPedido item = new(Guid.CreateVersion7(), new(null, NomeDaMae, "pessoa"), ConteudoCifradoDoParecer.Reidratar([1]), [1]);
        ConclusaoCifrada cifrada = new(Guid.CreateVersion7(), ConteudoCifradoDasMarcacoes.Reidratar([2]), null,
            [new(Formulario, comprovante.Id, [item])], []);
        ConclusaoDaPreAnalise conclusao = _cenario.Avaliacao.ConcluirPreAnalise(
            _cenario.Designacao, cifrada, [comprovante.Id], null, CenarioDoParecerDeTeste.Instante).Value!;
        Registrar(conclusao, item.Id, _banca.Id);
        ConclusaoDaConvocacao daConvocacao = new(conclusao, _banca.Id);
        PedidoDeReenvio pedido = conclusao.Pedidos.Single();
        ItemEntregue entregue = new(pedido.Itens.Single(), comprovante, SituacaoDoPedidoDeReenvio.Aberto);
        return new([new(daConvocacao, pedido, null, [entregue])], [], [comprovante], [daConvocacao]);
    }

    private Task<CadastroAbertoDto> LerAsync(Guid designacaoId)
    {
        ConteudoDoCadastro doParecer = _cenario.Lido().Conteudo;
        ConteudoDoCadastro conteudo = doParecer with
        {
            DadosDeclarados = [new SecaoDeclaradaDto(Formulario, "dados", null, [Dado()], [])],
            PreAnalise = new(_banca, []),
        };
        return Leitura().CompletarAsync(Aberto(conteudo), conteudo,
            new(new CadastroRecebido(_cenario.Avaliacao, _cenario.Encaminhamento), _banca,
                new LeitorDosCadastros(_banca.Id, designacaoId, new DecisaoPermitida(null!, null!, null!), Decisao: null!)),
            salvas: null, CancellationToken.None);
    }

    private LeituraDaPreAnalise Leitura() => new(new FormulariosDaBancaNaConvocacao(_convocacoes, _processos, _codecs),
        Substitute.For<IPreenchimentoDaConvocacaoRepository>(), new RelogioFixo(CenarioDoParecerDeTeste.Instante),
        new(_cenario.Avaliacoes, Substitute.For<IComprovanteDaInscricaoRepository>(),
            new(Substitute.For<IPreenchimentoDaConvocacaoRepository>(), _cenario.Cifrador)),
        new(_motivos, _cenario.Cifrador, Substitute.For<IComprovanteDaInscricaoRepository>()), _cenario.Cadastros);

    private void Concluir(Guid? bancaId = null)
    {
        ItemCifradoDoPedido item = new(Guid.CreateVersion7(), new(null, NomeDaMae, null), ConteudoCifradoDoParecer.Reidratar([1]), [1]);
        ConclusaoCifrada cifrada = new(Guid.CreateVersion7(), ConteudoCifradoDasMarcacoes.Reidratar([2]),
            ConteudoCifradoDoParecer.Reidratar([3]), [new(Formulario, null, [item])], []);
        ConclusaoDaPreAnalise conclusao = _cenario.Avaliacao
            .ConcluirPreAnalise(_cenario.Designacao, cifrada, [_cenario.ComprovanteId], null, CenarioDoParecerDeTeste.Instante).Value!;
        Registrar(conclusao, item.Id, bancaId ?? _banca.Id);
    }

    private void Registrar(ConclusaoDaPreAnalise conclusao, Guid itemId, Guid bancaId)
    {
        _cenario.Avaliacoes.ListarConclusoesDaConvocacaoAsync(default, default, default)
            .ReturnsForAnyArgs([new ConclusaoDaConvocacao(conclusao, bancaId)]);
        _cenario.Cifrador.DecifrarItemDoPedidoAsync(default, default!, default)
            .ReturnsForAnyArgs(new ConteudoDoItemDoPedido(itemId, _motivo, "Envie de novo."));
        _cenario.Cifrador.DecifrarParecerPreliminarAsync(default, default!, default)
            .ReturnsForAnyArgs(new ConteudoDoParecerPreliminar(conclusao.Id, _motivo, "Falta a assinatura."));
    }

    private Guid OferecerMotivo()
    {
        MotivoDeDecisao origem = MotivoDeDecisao.Criar(new(
            TipoMotivoDeDecisao.AnaliseDocumental.Codigo(), "M2", "Documento ilegível", null, SentidoDoMotivo.Desfavoravel)).Value!;
        _motivos.ListarDaVersaoPublicadaAsync(default, default, default).ReturnsForAnyArgs([MotivoDeDecisaoDoProcesso.Copiar(
            _cenario.Encaminhamento.ProcessoSeletivoId, LugarDaDecisao.DaEtapa(Guid.CreateVersion7()), origem, 1, null)]);
        return origem.Id;
    }

    private void PublicarFormulario()
    {
        Guid processoId = _cenario.Encaminhamento.ProcessoSeletivoId;
        DateTimeOffset fim = CenarioDoParecerDeTeste.Instante.AddDays(5);
        VersaoConfiguracao versao = DivulgacaoDeTeste.VersaoSemReferenciaTemporal(processoId);
        DivulgacaoDeTeste.ConfigurarVersao(_processos, _codecs, versao, BancaDePreAnaliseDeTeste.Configuracao(
            _banca, BancaDePreAnaliseDeTeste.DaFase, new FormularioPedidoDeTeste(Formulario, fim)));
        _convocacoes.DaInscricaoAsync(_cenario.Encaminhamento.InscricaoId, Arg.Any<CancellationToken>()).Returns(
            [new ConvocacaoView(_cenario.Encaminhamento.ConvocacaoId, _cenario.Encaminhamento.ChamadaId, _cenario.Encaminhamento.InscricaoId, 1,
                processoId, BancaDePreAnaliseDeTeste.FaseDaChamada, versao.Id,
                new PeriodoDeEnvioView(CenarioDoParecerDeTeste.Instante.AddDays(-5), fim),
                new GrupoDeVagasDeOrigemView(Guid.CreateVersion7(), "AC", "Ampla concorrência"))]);
    }

    private CadastroAbertoDto Aberto(ConteudoDoCadastro conteudo) => new(_cenario.Avaliacao.Id, "1", null, null!, null!, "EM_ANALISE",
        AtribuidaAMim: true, AtribuidaA: null, ETag: "\"1\"")
    {
        MotivosDeDecisao = [],
        ItensDeConferencia = [],
        Itens = conteudo.Documentos.Itens,
        EnviadoEm = CenarioDoParecerDeTeste.Instante,
        ImpedimentosDoParecer = [],
        DadosDeclarados = conteudo.DadosDeclarados,
        DadosCalculados = conteudo.DadosCalculados,
    };

    private static DadoAnalisadoDto Dado() => new(NomeDaMae, "Nome da mãe", string.Empty,
        CodigoComRotulo<FormaDoValorDoItem>.De(Enum.GetValues<FormaDoValorDoItem>()[^1]),
        CodigoComRotulo<ExibicaoDoValorDoItem>.De(Enum.GetValues<ExibicaoDoValorDoItem>()[^1]), SemAcesso: false, Valor: null);
}
