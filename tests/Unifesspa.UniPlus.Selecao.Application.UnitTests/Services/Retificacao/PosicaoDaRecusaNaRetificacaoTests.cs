namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.Retificacao;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.DocumentoDaConfiguracao;
using Unifesspa.UniPlus.Selecao.Application.Services.Retificacao;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Publicacao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.Retificacao.PublicacaoDoDocumentoDeTeste;

/// <summary>
/// A conferência feita ao congelar nomeia a parte pela posição que ela tem na configuração. A recusa que chega a quem enviou o
/// arquivo aponta a mesma parte na posição em que o arquivo a trouxe, seja qual for a ordem em que a lista foi escrita.
/// </summary>
public sealed class PosicaoDaRecusaNaRetificacaoTests
{
    // As conferências apontam a lista ou o bloco inteiro, e nunca um item: só a leitura do documento recusa um item destes, e ela
    // já conhece a posição enviada.
    private static readonly string[] SemRecusaPorItem =
    [
        "atendimento", "basesLegais", "cadastroDeReserva", "camposPublicos", "categoriasDocumentoCodigos", "codigosDosDados", "enquadramento", "fundamentos", "lista",
        "modalidadeCodigos", "ocorrenciasEsperadas", "regras", "tiposDeDecisao", "valor", "valores",
    ];

    // O nome que as conferências dão ao que o documento chama de outro modo; o cronograma não aparece no nome.
    private static readonly Dictionary<string, string> NomesNasConferencias = new(StringComparer.Ordinal)
    {
        ["cronograma"] = string.Empty,
        ["publicacoesPrevistas"] = "produtos",
        ["procedimentosDeRecurso"] = "procedimentos",
    };

    [Fact]
    public async Task OrigemDasCausas_ListasEmOutraOrdem_ApontamAsMesmasPartes()
    {
        IReadOnlyList<(string Campo, string Parte)> naOrdemOriginal = await PartesApontadasAsync(Completo());
        IReadOnlyList<(string Campo, string Parte)> naOrdemInvertida = await PartesApontadasAsync(ListasEmOutraOrdemDeTeste.Inverter(Completo()));

        naOrdemOriginal.Should().HaveCountGreaterThan(100);
        string.Join('\n', naOrdemInvertida.Except(naOrdemOriginal).Select(static parte => parte.Campo)).Should().BeEmpty();
        naOrdemInvertida.Should().HaveSameCount(naOrdemOriginal);
    }

    [Fact]
    public async Task NoDocumento_ItemForaDoCatalogoComItensEmOutraPosicao_ApontaOItemEnviado()
    {
        JsonObject enviado = ListasEmOutraOrdemDeTeste.Inverter(Completo());
        (ProcessoSeletivo processo, OrigemDoCongelamento origem) = await AplicarAsync(enviado);
        Result conferencia = ConferenciaDeColetabilidadeDeDados.Conferir(processo, new Dictionary<string, DadoCandidatoView>());

        IReadOnlyList<FieldError> causas = ConferenciaDaConfiguracaoAoCongelar.NoDocumento(conferencia.Errors, processo.Declaracao(), origem);

        causas.Select(static causa => causa.Field).Should().OnlyHaveUniqueItems();
        causas.Select(causa => PonteiroJson.Resolver(enviado, causa.Field!)!.GetValue<string>())
            .Should().Equal(processo.DadosColetados.Concat(processo.GruposColetados.SelectMany(static grupo => grupo.Subitens)).Select(static dado => dado.DadoCodigo));
    }

    // Cada item de lista pelo nome que as conferências lhe dão, com o conteúdo que o arquivo traz no lugar apontado.
    private static async Task<IReadOnlyList<(string Campo, string Parte)>> PartesApontadasAsync(JsonObject enviado)
    {
        (ProcessoSeletivo processo, OrigemDoCongelamento origem) = await AplicarAsync(enviado);
        OrigemNoDocumento posicoes = origem.OrigemDasCausas(processo.Declaracao());
        return [.. Partes(enviado, string.Empty, campo => PonteiroJson.Resolver(enviado, PonteiroNoDocumento.Converter(campo, posicoes)!))];
    }

    private static IEnumerable<(string Campo, string Parte)> Partes(JsonNode? no, string campo, Func<string, JsonNode?> apontado) => no switch
    {
        JsonObject objeto => objeto.Where(static propriedade => !SemRecusaPorItem.Contains(propriedade.Key))
            .SelectMany(propriedade => Partes(propriedade.Value, Campo(campo, propriedade.Key), apontado)),
        JsonArray itens => Enumerable.Range(0, itens.Count).Select(posicao => $"{campo}[{posicao}]")
            .SelectMany(item => Partes(apontado(item), item, apontado).Prepend((item, EmOrdemDeConteudo(apontado(item))?.ToJsonString() ?? string.Empty))),
        _ => [],
    };

    private static string Campo(string campo, string nome) =>
        string.Join('.', new[] { campo, NomesNasConferencias.GetValueOrDefault(nome, nome) }.Where(static trecho => trecho.Length > 0));

    private static async Task<(ProcessoSeletivo Processo, OrigemDoCongelamento Origem)> AplicarAsync(JsonObject enviado)
    {
        (ProcessoSeletivo processo, VersaoConfiguracao versao) = PublicarComOProcesso(Completo());
        MarcarComoPublicado(processo, versao);
        DeclaracoesDoDocumento declaracoes = DeclaracoesDoDocumentoLidas.De(enviado);
        DocumentoDaRetificacao documento = DocumentoDaRetificacao.DoProcesso(Comparar(versao, enviado), PeriodosRetificados.Das(declaracoes), processo, declaracoes, enviado);
        RetificacaoPeloDocumento retificacao = new(new(versao, PrecondicaoIfMatch.Curinga, "Correção", Result<EnvelopeReidratado>.Failure(new DomainError("Teste.NaoLida", "Não lida."))), documento);
        Result<OrigemDoCongelamento> aplicada = await retificacao.AplicarAoProcessoAsync(
            Servico(), processo, new InstanteDoComando(DateTimeOffset.UnixEpoch, new DateOnly(1970, 1, 1)), CancellationToken.None);
        aplicada.IsSuccess.Should().BeTrue(aplicada.Error?.Message);
        return (processo, aplicada.Value!);
    }

    private static AplicacaoDoDocumentoDaRetificacao Servico()
    {
        CenarioDoRascunho cadastros = new();
        ExigenciasEFormulariosJaPublicados publicados = new(Substitute.For<IProcessoSeletivoRepository>(), Substitute.For<IRegistroCodecsEnvelope>());
        return new(new(cadastros.CadastrosCitados), new(cadastros.CadastrosCitados), new(publicados, Comparacao), Comparacao);
    }

    private static JsonNode? EmOrdemDeConteudo(JsonNode? no) => no switch
    {
        JsonObject objeto => new JsonObject(objeto.Select(static propriedade => KeyValuePair.Create(propriedade.Key, EmOrdemDeConteudo(propriedade.Value)))),
        JsonArray itens => new JsonArray([.. itens.Select(EmOrdemDeConteudo).OrderBy(static item => item?.ToJsonString(), StringComparer.Ordinal)]),
        _ => no?.DeepClone(),
    };
}
