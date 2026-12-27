namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.PreAnalise;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs.AnaliseDosCadastros;
using Unifesspa.UniPlus.Selecao.Application.DTOs.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.AtribuicaoDosCadastros;
using Unifesspa.UniPlus.Selecao.Application.Services.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.PreAnalise;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.AnaliseDosCadastros;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.PreAnalise;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class PedidosQueOLeitorPodeVerTests : CenarioDaPreAnaliseDoCadastro
{
    [Theory(DisplayName = "O pedido só fica no documento que quem lê pode abrir, entregue ou não")]
    [InlineData(true, true, true)]
    [InlineData(true, false, false)]
    [InlineData(false, false, false)]
    [InlineData(false, true, true)]
    public void QueOLeitorPodeVer_DocumentoConformeAcesso_ConservaSomentePermitido(bool temArquivo, bool acesso, bool esperado)
    {
        DocumentoExigido exigencia = DocumentoDoFormulario();
        DocumentoDoCadastro documento = Entregue(exigencia) with { AcessoPermitido = acesso, Arquivos = temArquivo ? Entregue(exigencia).Arquivos : [] };
        _documentos = [documento];
        EntregaDaPreAnalise entrega = Entrega(new(exigencia.Id, null, null));

        EntregaDaPreAnalise resultado = PedidosNaLeituraDaBanca.QueOLeitorPodeVer(entrega, Lido().Documentos!.Conteudo, []);

        resultado.Pedidos.Should().HaveCount(esperado ? 1 : 0);
        resultado.Conclusoes.Should().BeSameAs(entrega.Conclusoes);
        resultado.ComParecer.Should().BeSameAs(entrega.ComParecer);
        resultado.Comprovantes.Should().BeSameAs(entrega.Comprovantes);
    }

    [Theory(DisplayName = "O pedido de dado fechado, de outra pessoa do grupo ou de item fora do cadastro sai")]
    [InlineData("dado")]
    [InlineData("ocorrência")]
    [InlineData("ausente")]
    public void QueOLeitorPodeVer_ItemSemAcessoOuCorrespondencia_RemovePedido(string caso)
    {
        DocumentoExigido exigencia = DocumentoDoFormulario();
        _documentos = [Entregue(exigencia) with { OcorrenciaId = "primeira" }];
        ItemDoPedido item = caso switch
        {
            "dado" => new(null, NomeDaMae, null),
            "ocorrência" => new(exigencia.Id, null, "segunda"),
            _ => new(Guid.CreateVersion7(), null, null),
        };
        SecaoDeclaradaDto[] dados = [new(Formulario, "dados", null, [Dado() with { SemAcesso = true }], [])];

        EntregaDaPreAnalise resultado = PedidosNaLeituraDaBanca.QueOLeitorPodeVer(Entrega(item), Lido().Documentos!.Conteudo, dados);

        resultado.Pedidos.Should().BeEmpty();
    }

    [Fact(DisplayName = "O pedido de documento fechado não se decifra, e o parecer preliminar continua na leitura")]
    public async Task CompletarAsync_PedidoDeDocumentoFechado_NaoDecifraItemEMantemParecer()
    {
        DocumentoExigido exigencia = DocumentoDoFormulario();
        _documentos = [Entregue(exigencia) with { AcessoPermitido = false }];
        EntregaDaPreAnalise entrega = Entrega(new(exigencia.Id, null, null));
        Guid itemId = entrega.Pedidos.Single().Itens.Single().Gravado.Id;
        PrepararLeitura(entrega);
        ConteudoDoCadastro conteudo = Lido().Documentos!.Conteudo;

        CadastroAbertoDto aberto = await Leitura().CompletarAsync(Aberto(conteudo), conteudo,
            new(new(_cenario.Avaliacao, _cenario.Encaminhamento), _banca,
                new(_banca.Id, _cenario.Designacao.Id, new DecisaoPermitida(null!, null!, null!), Decisao: null!)), null, CancellationToken.None);

        await _cenario.Cifrador.DidNotReceive().DecifrarItemDoPedidoAsync(itemId, Arg.Any<ConteudoCifradoDoParecer>(), Arg.Any<CancellationToken>());
        aberto.PareceresPreliminares.Should().ContainSingle().Which.Texto.Should().Be("Falta a assinatura.");
    }

    private void PrepararLeitura(EntregaDaPreAnalise entrega)
    {
        PublicarFormulario(CenarioDoParecerDeTeste.Instante.AddDays(5));
        _cenario.Avaliacoes.ListarConclusoesDaConvocacaoAsync(default, default, default).ReturnsForAnyArgs(entrega.Conclusoes);
    }

    private LeituraDaPreAnalise Leitura()
    {
        IMotivoDeDecisaoDoProcessoRepository motivos = Substitute.For<IMotivoDeDecisaoDoProcessoRepository>();
        MotivoDeDecisao origem = MotivoDeDecisao.Criar(new(TipoMotivoDeDecisao.AnaliseDocumental.Codigo(),
            "M2", "Documento ilegível", null, SentidoDoMotivo.Desfavoravel)).Value!;
        _cenario.Cifrador.DecifrarParecerPreliminarAsync(default, default!, default).ReturnsForAnyArgs(
            chamada => new ConteudoDoParecerPreliminar(chamada.Arg<Guid>(), origem.Id, "Falta a assinatura."));
        motivos.ListarDaVersaoPublicadaAsync(default, default, default).ReturnsForAnyArgs([MotivoDeDecisaoDoProcesso.Copiar(
            _cenario.Encaminhamento.ProcessoSeletivoId, LugarDaDecisao.DaEtapa(Guid.CreateVersion7()), origem, 1, null)]);
        return new(Formularios(), Substitute.For<IPreenchimentoDaConvocacaoRepository>(), DivulgacaoDeTeste.Relogio,
            new(_cenario.Avaliacoes, Substitute.For<IComprovanteDaInscricaoRepository>(), new(Preenchimentos(), _cenario.Cifrador)),
            new(motivos, _cenario.Cifrador, Substitute.For<IComprovanteDaInscricaoRepository>()), _cenario.Cadastros);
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

    private EntregaDaPreAnalise Entrega(ItemDoPedido chave)
    {
        ItemCifradoDoPedido item = new(Guid.CreateVersion7(), chave, ConteudoCifradoDoParecer.Reidratar([1]), [1]);
        ConclusaoCifrada cifrada = new(Guid.CreateVersion7(), ConteudoCifradoDasMarcacoes.Reidratar([2]),
            ConteudoCifradoDoParecer.Reidratar([3]), [new(Formulario, null, [item])], []);
        ConclusaoDaPreAnalise conclusao = _cenario.Avaliacao.ConcluirPreAnalise(
            _cenario.Designacao, cifrada, [_cenario.ComprovanteId], null, CenarioDoParecerDeTeste.Instante).Value!;
        ConclusaoDaConvocacao daConvocacao = new(conclusao, _banca.Id);
        PedidoDeReenvio pedido = conclusao.Pedidos.Single();
        return new([new(daConvocacao, pedido, null, [new(pedido.Itens.Single(), null, SituacaoDoPedidoDeReenvio.Aberto)])],
            [daConvocacao], [], [daConvocacao]);
    }
}
