namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.PreAnalise;

using AwesomeAssertions;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Selecao.Application.DTOs.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.PreAnalise;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.AnaliseDosCadastros;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.PreAnalise;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class ArquivoReenviadoNaLeituraDaBancaTests : CenarioDaPreAnaliseDoCadastro
{
    private readonly DocumentoExigido _recebe = DocumentoExigidoDeTeste.Novo().Criar("recebe").Value!;
    private readonly DocumentoExigido _independente = DocumentoExigidoDeTeste.Novo().Criar("independente").Value!;

    [Theory(DisplayName = "A troca marca todos os documentos do mesmo arquivo, e o pedido fica só no documento em que foi feito")]
    [InlineData(false)]
    [InlineData(true)]
    public void NosDocumentos_PedidoEmDocumentoQueCompartilhaArquivo_MarcaOsTres(bool pedirNaQueUsa)
    {
        DocumentoExigido[] exigencias = Exigencias();
        DocumentoExigido pedido = exigencias[pedirNaQueUsa ? 1 : 0];
        ConteudoDoCadastro conteudo = Conteudo(exigencias);
        EntregaDaPreAnalise entrega = Entrega(new(pedido.Id, null, null), SituacaoDoPedidoDeReenvio.AlteradoNoFormulario);
        PedidoDeReenvioDoItemDto motivo = new(Guid.CreateVersion7(), null!, "Explique.", DateTimeOffset.UnixEpoch, null!);
        ILookup<ItemDoPedido, PedidoDeReenvioDoItemDto> porItem = new[] { (Chave: new ItemDoPedido(pedido.Id, null, null), Motivo: motivo) }
            .ToLookup(static entrada => entrada.Chave, static entrada => entrada.Motivo);

        IReadOnlyList<ItemDoCadastroDto> resultado = PedidosNaLeituraDaBanca.NosDocumentos(conteudo, porItem, entrega, exigencias);

        resultado.Select(static item => item.ArquivoReenviado).Should().Equal(true, true, true, false);
        resultado.Where(static item => item.PedidosDeReenvio is not null).Should().ContainSingle()
            .Which.Exigencia.Id.Should().Be(pedido.Id);
        resultado.Single(item => item.Exigencia.Id == pedido.Id).PedidosDeReenvio.Should().ContainSingle().Which.Should().Be(motivo);
    }

    [Theory(DisplayName = "Sem troca depois do pedido vigente, nenhum documento é marcado")]
    [InlineData(SituacaoDoPedidoDeReenvio.Aberto)]
    [InlineData(SituacaoDoPedidoDeReenvio.PrazoEncerrado)]
    [InlineData(SituacaoDoPedidoDeReenvio.SubstituidoPorNovoPedido)]
    public void NosDocumentos_PedidoSemTroca_NaoMarca(SituacaoDoPedidoDeReenvio situacao)
    {
        DocumentoExigido[] exigencias = Exigencias();
        ConteudoDoCadastro conteudo = Conteudo(exigencias);
        EntregaDaPreAnalise entrega = Entrega(new(_recebe.Id, null, null), situacao);

        Marcas(conteudo, entrega, exigencias).Should().OnlyContain(static marca => !marca);
    }

    [Fact(DisplayName = "A troca do arquivo de uma pessoa do grupo não marca o de outra")]
    public void NosDocumentos_OutraOcorrencia_NaoMarca()
    {
        DocumentoExigido[] exigencias = Exigencias();
        ConteudoDoCadastro conteudo = Conteudo(exigencias, "primeira");
        EntregaDaPreAnalise entrega = Entrega(new(_recebe.Id, null, "segunda"), SituacaoDoPedidoDeReenvio.AlteradoNoFormulario);

        Marcas(conteudo, entrega, exigencias).Should().OnlyContain(static marca => !marca);
    }

    [Theory(DisplayName = "A marca exige abrir o documento marcado e o documento em que o pedido foi feito")]
    [InlineData(false, true, false, false)]
    [InlineData(true, false, true, false)]
    [InlineData(true, true, true, true)]
    public void NosDocumentos_AcessoAoPedidoEAoDestino_RespeitaAmbos(bool acessoPedido, bool acessoDestino, bool primeira, bool segunda)
    {
        DocumentoExigido[] exigencias = Exigencias();
        ConteudoDoCadastro conteudo = Conteudo(exigencias, acessoPedido: acessoPedido, acessoDestino: acessoDestino);
        EntregaDaPreAnalise entrega = PedidosNaLeituraDaBanca.QueOLeitorPodeVer(
            Entrega(new(_recebe.Id, null, null), SituacaoDoPedidoDeReenvio.AlteradoNoFormulario), conteudo, []);

        Marcas(conteudo, entrega, exigencias).Take(2).Should().Equal(primeira, segunda);
    }

    [Fact(DisplayName = "A alteração de um dado pedido não marca documento")]
    public void NosDocumentos_PedidoDeDado_NaoMarca()
    {
        DocumentoExigido[] exigencias = Exigencias();
        ConteudoDoCadastro conteudo = Conteudo(exigencias);
        EntregaDaPreAnalise entrega = Entrega(new(null, NomeDaMae, null), SituacaoDoPedidoDeReenvio.AlteradoNoFormulario);

        Marcas(conteudo, entrega, exigencias).Should().OnlyContain(static marca => !marca);
    }

    private DocumentoExigido[] Exigencias() => [_recebe, DocumentoExigidoDeTeste.Novo().ComOArquivoDe(_recebe).Criar("usa").Value!,
        DocumentoExigidoDeTeste.Novo().ComOArquivoDe(_recebe).Criar("outra").Value!, _independente];

    private ConteudoDoCadastro Conteudo(DocumentoExigido[] exigencias, string? ocorrencia = null, bool acessoPedido = true, bool acessoDestino = true)
    {
        _documentos = [.. exigencias.Select((exigencia, indice) => Entregue(exigencia) with
            { OcorrenciaId = ocorrencia, AcessoPermitido = indice == 0 ? acessoPedido : acessoDestino })];
        ConteudoDoCadastro conteudo = Lido().Documentos!.Conteudo;
        return conteudo with { Documentos = conteudo.Documentos with { Itens = [.. exigencias.Select(exigencia => Item(exigencia, ocorrencia))] } };
    }

    private static ItemDoCadastroDto Item(DocumentoExigido exigencia, string? ocorrencia) => new()
    {
        Exigencia = new(exigencia.Id, exigencia.TipoDocumentoNome),
        Pessoa = ocorrencia is null ? null : new(ocorrencia, "Pessoa") { GrupoCodigo = "GRUPO" },
        FormularioCodigo = Formulario,
        FormatosAceitos = [],
        Obrigatoria = true,
        Dispensada = false,
        Indefinida = false,
        SoParaConferir = false,
        Situacao = CodigoComRotulo<SituacaoDaEntrega>.De(SituacaoDaEntrega.Entregue),
    };

    private static IEnumerable<bool> Marcas(ConteudoDoCadastro conteudo, EntregaDaPreAnalise entrega, DocumentoExigido[] exigencias) =>
        PedidosNaLeituraDaBanca.NosDocumentos(conteudo, Array.Empty<(ItemDoPedido Chave, PedidoDeReenvioDoItemDto Pedido)>()
            .ToLookup(static entrada => entrada.Chave, static entrada => entrada.Pedido), entrega, exigencias)
            .Select(static item => item.ArquivoReenviado);

    private EntregaDaPreAnalise Entrega(ItemDoPedido chave, SituacaoDoPedidoDeReenvio situacao)
    {
        ItemCifradoDoPedido item = new(Guid.CreateVersion7(), chave, ConteudoCifradoDoParecer.Reidratar([1]), [1]);
        ConclusaoCifrada cifrada = new(Guid.CreateVersion7(), ConteudoCifradoDasMarcacoes.Reidratar([2]), null, [new(Formulario, null, [item])], []);
        ConclusaoDaPreAnalise conclusao = _cenario.Avaliacao.ConcluirPreAnalise(
            _cenario.Designacao, cifrada, [_cenario.ComprovanteId], null, CenarioDoParecerDeTeste.Instante).Value!;
        ConclusaoDaConvocacao daConvocacao = new(conclusao, _banca.Id);
        PedidoDeReenvio pedido = conclusao.Pedidos.Single();
        return new([new(daConvocacao, pedido, null, [new(pedido.Itens.Single(), null, situacao)])], [], [], [daConvocacao]);
    }
}
