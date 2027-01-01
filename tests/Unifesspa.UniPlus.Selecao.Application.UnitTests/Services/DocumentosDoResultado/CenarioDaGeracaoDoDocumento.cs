namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.DocumentosDoResultado;

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Time.Testing;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Application.Abstractions.Storage;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Services.DocumentosDoResultado;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.DocumentosDoResultado;

using static PedidoDeTeste;

/// <summary>
/// Um documento pedido e a geração dele, sem banco, armazenamento nem serviço de PDF. O relógio só anda quando o teste ou uma espera o adianta.
/// </summary>
internal sealed class CenarioDaGeracaoDoDocumento
{
    /// <summary>Os dois anexos da origem de teste, cada um em um PDF e uma planilha.</summary>
    internal const int Arquivos = 4;

    /// <summary>Os arquivos que passam pelo serviço de PDF.</summary>
    internal const int Pdfs = 2;

    private readonly IArquivosAApagarRepository _arquivosAApagar = Substitute.For<IArquivosAApagarRepository>();
    private readonly IDocumentoAPublicarRepository _documentosAPublicar = Substitute.For<IDocumentoAPublicarRepository>();
    private readonly IUnitOfWork _unidadeDeTrabalho = Substitute.For<IUnitOfWork>();
    private readonly IGeradorDePdf _gerador = Substitute.For<IGeradorDePdf>();
    private readonly IGeradorDePlanilha _geradorDePlanilha = Substitute.For<IGeradorDePlanilha>();
    private readonly IArmazenamentoDosArquivosVerificados _armazenamento = Substitute.For<IArmazenamentoDosArquivosVerificados>();
    private readonly IDocumentosDoResultadoRepository _documentos = Substitute.For<IDocumentosDoResultadoRepository>();
    private readonly ILogger<GeracaoDoDocumentoDoResultado> _logger = Substitute.For<ILogger<GeracaoDoDocumentoDoResultado>>();

    internal static readonly IReadOnlyDictionary<Guid, string> NomesDecifrados =
        new Dictionary<Guid, string> { [OrigemDeTeste.Inscricao] = "Pessoa Fictícia" };

    internal INomesDasInscricoes Nomes { get; } = Substitute.For<INomesDasInscricoes>();
    internal OrigemDeTeste Origem { get; }
    internal FakeTimeProvider Relogio { get; } = new(PedidoEm.AddMinutes(1));
    internal GravacaoSemBanco Gravacao { get; }
    internal DocumentoDoResultado Documento { get; } = PedidoDeTeste.Documento();

    /// <summary>O que a geração fez, na ordem.</summary>
    internal List<string> Passos { get; } = [];
    internal List<ArquivoAApagar> RemocoesMarcadas { get; } = [];
    internal List<string> ChavesGravadas { get; } = [];
    internal List<DocumentoAPublicar> Registrados { get; } = [];
    internal bool HouveTransacaoNaConversao { get; private set; }

    /// <summary>O que acontece em cada conversão, que recebe o número dela a partir de 1.</summary>
    internal Action<int, CancellationToken> AoConverter { get; set; } = static (_, _) => { };

    /// <summary>O que cada conversão espera antes de devolver o PDF.</summary>
    internal Func<Task> AntesDeTerminarAConversao { get; set; } = static () => Task.CompletedTask;
    internal Action AoGravarNoArmazenamento { get; set; } = static () => { };
    internal Action AoSalvarAMarcacao { get; set; } = static () => { };
    internal Action AoConferirAsRemocoes { get; set; } = static () => { };

    /// <summary>Até quando outra operação ocupa a trava da origem.</summary>
    internal DateTimeOffset OrigemOcupadaAte { get; set; }

    /// <summary>Até quando outra execução ocupa a linha do documento.</summary>
    internal DateTimeOffset LinhaOcupadaAte { get; set; }
    internal int Conversoes => Passos.Count(static passo => passo == "converter");

    internal IEnumerable<string> Mensagens => _logger.ReceivedCalls().Where(static chamada => chamada.GetMethodInfo().Name == nameof(ILogger.Log))
        .Select(static chamada => chamada.GetArguments()[2]!.ToString()!);

    internal CenarioDaGeracaoDoDocumento()
    {
        Gravacao = new(Relogio);
        Origem = new([]) { AoTravarFim = () => ExigirLivre(OrigemOcupadaAte) };
        _logger.IsEnabled(Arg.Any<LogLevel>()).Returns(true);
        Nomes.DecifrarAsync(Arg.Any<IReadOnlyList<NomeGravado>>(), Arg.Any<CancellationToken>()).Returns(NomesDecifrados);
        ComAAgendaDeLimpeza();
        ComAConversaoEOArmazenamento();
        ComAsLeiturasDoDocumento();
    }

    internal Task GerarAsync(CancellationToken cancellationToken = default) => Geracao().GerarAsync(Documento.Id, cancellationToken);

    internal GeracaoDoDocumentoDoResultado Geracao()
    {
        OrigensDoDocumento origens = new(Origem, Origem);
        ConferenciaDosDadosDoDocumento conferencia = new(Gravacao, origens);
        GravacaoDosArquivosDoDocumento arquivos = new(
            _arquivosAApagar, _unidadeDeTrabalho, _gerador, _geradorDePlanilha, _armazenamento, _documentosAPublicar, Relogio);
        FimDaGeracaoDoDocumento fim = new(Gravacao, _documentos, origens, conferencia, arquivos, Relogio);
        return new(_documentos, conferencia, new(Nomes), arquivos, fim, Relogio, _logger);
    }

    private void ComAAgendaDeLimpeza()
    {
        _arquivosAApagar.When(static agenda => agenda.AgendarLimpezaAsync(Arg.Any<string>(), Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>()))
            .Do(chamada => Passar("agendar", () => RemocoesMarcadas.Add(ArquivoAApagar.Agendar(chamada.ArgAt<string>(0), chamada.ArgAt<DateTimeOffset>(1)))));
        _unidadeDeTrabalho.When(static unidade => unidade.SalvarAlteracoesAsync(Arg.Any<CancellationToken>())).Do(_ => Passar("salvar", AoSalvarAMarcacao));
        _arquivosAApagar.ListarDasChavesAsync(Arg.Any<IReadOnlyCollection<string>>(), Arg.Any<CancellationToken>()).Returns(chamada =>
        {
            AoConferirAsRemocoes();
            return RemocoesMarcadas.Where(marcada => chamada.ArgAt<IReadOnlyCollection<string>>(0).Contains(marcada.ObjectKey)).ToArray();
        });
        _arquivosAApagar.When(static agenda => agenda.RemoverChaveAgendadaAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()))
            .Do(chamada => RemocoesMarcadas.RemoveAll(marcada => marcada.Id == chamada.ArgAt<Guid>(0)));
        _documentosAPublicar.When(static registros => registros.AdicionarAsync(Arg.Any<DocumentoAPublicar>(), Arg.Any<CancellationToken>()))
            .Do(chamada => Registrados.Add(chamada.ArgAt<DocumentoAPublicar>(0)));
    }

    private void ComAConversaoEOArmazenamento()
    {
        _gerador.GerarAsync(Arg.Any<DocumentoComTabelas>(), Arg.Any<CancellationToken>())
            .Returns(chamada => ConverterAsync(chamada.ArgAt<CancellationToken>(1)));
        _geradorDePlanilha.Gerar(Arg.Any<PlanilhaDoResultado>()).Returns(_ => GerarPlanilha());
        _armazenamento.When(static destino => destino.GravarAsync(
                Arg.Any<string>(), Arg.Any<ReadOnlyMemory<byte>>(), Arg.Any<string>(), Arg.Any<CancellationToken>()))
            .Do(chamada => Passar("gravar", () =>
            {
                AoGravarNoArmazenamento();
                ChavesGravadas.Add(chamada.ArgAt<string>(0));
            }));
    }

    private async Task<byte[]> ConverterAsync(CancellationToken cancellationToken)
    {
        HouveTransacaoNaConversao |= Gravacao.TransacaoAberta;
        Passar("converter", () => AoConverter(Conversoes, cancellationToken));
        await AntesDeTerminarAConversao();
        return "%PDF-1.7 arquivo fictício"u8.ToArray();
    }

    private byte[] GerarPlanilha()
    {
        HouveTransacaoNaConversao |= Gravacao.TransacaoAberta;
        Passar("planilha", static () => { });
        return "PK planilha fictícia"u8.ToArray();
    }

    private void ComAsLeiturasDoDocumento()
    {
        _documentos.ObterAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(chamada => DeId(chamada.ArgAt<Guid>(0)));
        _documentos.ObterParaAlteracaoAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(chamada =>
        {
            ExigirLivre(LinhaOcupadaAte);
            return DeId(chamada.ArgAt<Guid>(0));
        });
    }

    private DocumentoDoResultado? DeId(Guid id) => Documento.Id == id ? Documento : null;

    private void ExigirLivre(DateTimeOffset ocupadaAte)
    {
        if (Relogio.GetUtcNow() < ocupadaAte)
            throw new EsperaPelaTravaEsgotadaException(new FalhaDoBancoDeTeste(passageira: true));
    }

    private void Passar(string passo, Action acao)
    {
        Passos.Add(passo);
        acao();
    }
}
