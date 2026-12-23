namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.PreAnalise;

using System.Text;
using System.Text.Json;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Services.PreAnalise;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.PreAnalise;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.CadastroDeReserva;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>A situação do pedido feito na exigência que usa o arquivo enviado em outra (ADR-0072).</summary>
public sealed class SituacoesDosItensPedidosTests
{
    private const string Formulario = "HABILITACAO";

    private static readonly DateTimeOffset Inicio = new(2026, 2, 2, 12, 0, 0, TimeSpan.Zero);
    private static readonly Guid Inscricao = Guid.CreateVersion7();
    private static readonly Guid Convocacao = Guid.CreateVersion7();

    private readonly DocumentoExigido _queRecebe = Exigencia();
    private readonly DocumentoExigido _queUsa = Exigencia();
    private readonly ICifradorDoParecer _cifrador = Substitute.For<ICifradorDoParecer>();

    public SituacoesDosItensPedidosTests() => _cifrador.ResumirAsync(default, default, default)
        .ReturnsForAnyArgs(static chamada => Resumo(chamada.ArgAt<string?>(1)));

    [Theory(DisplayName = "O pedido na que usa o arquivo segue aberto com o mesmo arquivo e é atendido pela troca na que o recebe")]
    [InlineData('a', "ABERTO")]
    [InlineData('b', "ALTERADO_NO_FORMULARIO")]
    public async Task Dizer_PedidoNaQueUsaOArquivoDeOutra_AcompanhaOArquivo(char enviado, string situacao)
    {
        ComprovanteInscricao conferido = Enviado('a', Inicio);
        PedidoDeReenvio pedido = Pedir(conferido);

        IReadOnlyList<ItemEntregue> itens = await new SituacoesDosItensPedidos(Substitute.For<IPreenchimentoDaConvocacaoRepository>(), _cifrador)
            .DizerAsync(pedido, (conferido, Enviado(enviado, Inicio.AddHours(3))), respostas: null, prazoEncerrado: false, CancellationToken.None);

        itens.Should().ContainSingle().Which.Situacao.Codigo().Should().Be(situacao);
    }

    private PedidoDeReenvio Pedir(ComprovanteInscricao conferido)
    {
        DesignacaoNaBanca designacao = DesignacaoNaBanca.Criar(Guid.CreateVersion7(), new PessoaDaBanca("emissor-de-teste", "avaliadora"),
            TitularidadeNaBanca.Titular, FuncaoNaBanca.Integrante, Inicio);
        Guid banca = Guid.CreateVersion7();
        AvaliacaoDaConvocacao avaliacao = AvaliacaoDaConvocacao.Do(EncaminhamentoDaConvocacao.Criar(
            new(Guid.CreateVersion7(), NumeroDaChamada.Criar(1).Value!, Guid.CreateVersion7(), Guid.CreateVersion7()),
            new(Convocacao, Inscricao, "LB_EP"), banca, banca, Inicio));
        avaliacao.Assumir(designacao, Inicio);
        ItemCifradoDoPedido item = new(Guid.CreateVersion7(), new(_queUsa.Id, null, null), ConteudoCifradoDoParecer.Reidratar([1]),
            Resumo(ArquivosAnalisados.De([new string('a', 64)]).Sha256DoConjunto));
        return avaliacao.ConcluirPreAnalise(designacao,
            new(Guid.CreateVersion7(), ConteudoCifradoDasMarcacoes.Reidratar([2]), null, [new(Formulario, conferido.Id, [item])], []),
            [conferido.Id], null, Inicio.AddHours(1)).Value!.Pedidos.Single();
    }

    // O comprovante é composto como no envio: o arquivo é da exigência que o recebe e consta nas duas.
    private ComprovanteInscricao Enviado(char conteudo, DateTimeOffset instante)
    {
        DocumentosDaInscricao documentos = new(
            [new(_queRecebe, SituacaoDoDocumento.Satisfeita, null, null, [], null),
                new(_queUsa, SituacaoDoDocumento.Satisfeita, null, null, [], null) { ExigenciaDeEnvio = _queRecebe }],
            new Dictionary<Guid, IReadOnlyList<PendenciaDaAvaliacao>>(), [])
        {
            CodigosDosFormulariosAvaliados = [CodigoDoFormulario.Criar(Formulario).Value!],
        };
        ArquivoConfirmado arquivo = new(Guid.CreateVersion7(), Guid.CreateVersion7(), _queRecebe.Id, null, FormatoPermitido.Pdf, 2048,
            new string(conteudo, 64), instante);
        return ComprovanteInscricao.EmitirDaConvocacao(Inscricao, "000123", instante,
            PreenchimentoDoCandidato.Criar(OpcoesDeCursoDaInscricao.Reidratar(null, null), new Dictionary<string, JsonElement>(),
                new Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>>(), []),
            new Dictionary<string, JsonElement>(), DocumentosDoComprovante.Compor(documentos, [arquivo]),
            new(Convocacao, Formulario, Guid.CreateVersion7(), new("LB_EP", "Baixa renda e escola pública"), null));
    }

    private static DocumentoExigido Exigencia() => DocumentoExigidoDeTeste.Novo().NaFase(Guid.CreateVersion7())
        .NoFormulario(CodigoDoFormulario.Criar(Formulario).Value!).ComTipo("HISTORICO", "Histórico escolar", "ESCOLA").Reidratar(Guid.CreateVersion7());

    private static byte[] Resumo(string? conteudo) => Encoding.UTF8.GetBytes(conteudo ?? string.Empty);
}
