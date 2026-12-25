namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.IndicacaoDaBanca;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Infrastructure.Core.Pagination;
using Unifesspa.UniPlus.Ingresso.Contracts;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Queries.IndicacaoDaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>A lista das pessoas de uma análise reúne as chamadas da fase, cada uma na versão do edital que ela fixou.</summary>
public sealed class ListaNasChamadasDaFaseTests
{
    private const string Ppi = "LB_PPI";
    private readonly CenarioDaIndicacao _cenario = new();

    [Fact(DisplayName = "A inscrição convocada em duas chamadas aparece uma vez em cada, sem se repetir entre as páginas, com um só registro")]
    public async Task Listar_InscricaoEmDuasChamadas_UmaLinhaPorConvocacao()
    {
        BancaDaEtapa banca = ComUmaAnalise();
        ConvocacaoView primeira = _cenario.QueEnviou(Ppi);
        ConvocacaoView segunda = EmOutraChamada(inscricaoId: primeira.InscricaoId);

        PaginaDeConvocacoesDaAnalise pagina = (await _cenario.ListarAsync(banca.Id, limite: 1, incluirTotal: true)).Value!;
        PaginaDeConvocacoesDaAnalise seguinte = (await _cenario.ListarAsync(banca.Id, limite: 1, pagina.Proximo)).Value!;
        PaginaDeConvocacoesDaAnalise juntas = (await _cenario.ListarAsync(banca.Id)).Value!;

        Convocacoes(pagina).Concat(Convocacoes(seguinte)).Should().Equal(NaOrdemDaLista(primeira, segunda));
        pagina.Total.Should().Be(2);
        seguinte.Proximo.Should().BeNull();
        juntas.Itens.Select(static item => (item.ConvocacaoId, item.Chamada.Id, item.Chamada.Numero))
            .Should().BeEquivalentTo([(primeira.Id, primeira.ChamadaId, 1), (segunda.Id, segunda.ChamadaId, 2)]);
        InscricoesDoUltimoRegistro().Should().Equal(primeira.InscricaoId);
    }

    [Fact(DisplayName = "Cada versão do edital é lida uma vez, e a chamada cuja versão não tem a análise não traz ninguém nem recusa")]
    public async Task Listar_ChamadasDeVersoesDiferentes_CadaUmaNaSua()
    {
        BancaDaEtapa documental = _cenario.Banca("a", TipoDeBanca.AnaliseDocumental, Ppi);
        _cenario.ComEtapas(CenarioDaIndicacao.Etapa(1, documental));
        ConvocacaoView antiga = _cenario.QueEnviou(Ppi);
        BancaDaEtapa entrevista = PublicarComEntrevista(documental);
        ConvocacaoView nova = EmOutraChamada();
        ConvocacaoView outraNova = EmOutraChamada();

        PaginaDeConvocacoesDaAnalise daDocumental = (await _cenario.ListarAsync(documental.Id)).Value!;
        await CadaUmaFoiLidaUmaVezAsync(antiga, nova);
        PaginaDeConvocacoesDaAnalise daEntrevista = (await _cenario.ListarAsync(entrevista.Id)).Value!;

        Convocacoes(daDocumental).Should().Equal(NaOrdemDaLista(antiga, nova, outraNova));
        Convocacoes(daEntrevista).Should().Equal(NaOrdemDaLista(nova, outraNova));
    }

    [Fact(DisplayName = "O filtro de chamada limita a lista e o total, e a chamada de outra fase não traz ninguém")]
    public async Task Listar_FiltradaPorChamada_SoAsDela()
    {
        BancaDaEtapa banca = ComUmaAnalise();
        ConvocacaoView primeira = _cenario.QueEnviou(Ppi);
        ConvocacaoView segunda = EmOutraChamada();
        ConvocacaoView deOutraFase = EmOutraChamada("outra_fase");

        PaginaDeConvocacoesDaAnalise daSegunda = (await _cenario.ListarAsync(banca.Id, incluirTotal: true, filtros: new() { ChamadaId = segunda.ChamadaId })).Value!;
        PaginaDeConvocacoesDaAnalise daOutra = (await _cenario.ListarAsync(banca.Id, incluirTotal: true, filtros: new() { ChamadaId = deOutraFase.ChamadaId })).Value!;
        PaginaDeConvocacoesDaAnalise daFase = (await _cenario.ListarAsync(banca.Id)).Value!;

        Convocacoes(daSegunda).Should().Equal(segunda.Id);
        daSegunda.Total.Should().Be(1);
        daOutra.Itens.Should().BeEmpty();
        daOutra.Total.Should().Be(0);
        Convocacoes(daFase).Should().Equal(NaOrdemDaLista(primeira, segunda));
    }

    [Fact(DisplayName = "A continuação de uma página não vale com outro filtro de chamada")]
    public async Task Listar_ContinuacaoEmOutroFiltro_Recusa()
    {
        BancaDaEtapa banca = ComUmaAnalise();
        ConvocacaoView primeira = _cenario.QueEnviou(Ppi);
        _cenario.QueEnviou(Ppi);
        _cenario.PublicarChamada();
        ConvocacaoView daSegunda = _cenario.QueEnviou(Ppi);
        PaginaDeConvocacoesDaAnalise semFiltro = (await _cenario.ListarAsync(banca.Id, limite: 1)).Value!;
        PaginaDeConvocacoesDaAnalise filtrada = (await _cenario.ListarAsync(banca.Id, limite: 1, filtros: new() { ChamadaId = primeira.ChamadaId })).Value!;

        Func<Task> comFiltro = () => _cenario.ListarAsync(banca.Id, limite: 1, semFiltro.Proximo, filtros: new() { ChamadaId = primeira.ChamadaId });
        Func<Task> comOutro = () => _cenario.ListarAsync(banca.Id, limite: 1, filtrada.Proximo, filtros: new() { ChamadaId = daSegunda.ChamadaId });

        await comFiltro.Should().ThrowAsync<CursorAnchorMismatchException>();
        await comOutro.Should().ThrowAsync<CursorAnchorMismatchException>();
    }

    [Fact(DisplayName = "A continuação de uma página não vale com outra análise")]
    public async Task Listar_ContinuacaoEmOutraAnalise_Recusa()
    {
        BancaDaEtapa documental = _cenario.Banca("a", TipoDeBanca.AnaliseDocumental, Ppi);
        BancaDaEtapa entrevista = _cenario.Banca("b", TipoDeBanca.Entrevista, Ppi);
        _cenario.ComEtapas(CenarioDaIndicacao.Etapa(1, documental), CenarioDaIndicacao.Etapa(2, entrevista));
        _cenario.QueEnviou(Ppi);
        _cenario.QueEnviou(Ppi);
        PaginaDeConvocacoesDaAnalise pagina = (await _cenario.ListarAsync(documental.Id, limite: 1)).Value!;

        Func<Task> comOutra = () => _cenario.ListarAsync(entrevista.Id, limite: 1, pagina.Proximo);

        await comOutra.Should().ThrowAsync<CursorAnchorMismatchException>();
    }

    [Fact(DisplayName = "Com 20 e com 2.000 pessoas a lista faz as mesmas consultas; só as respostas são lidas em partes de mil")]
    public async Task Listar_VinteOuDuasMil_MesmasConsultas()
    {
        List<string> comVinte = await ConsultasComAsync(20);
        List<string> comDuasMil = await ConsultasComAsync(2000);

        comDuasMil.Where(NaoLeRespostas).Should().Equal(comVinte.Where(NaoLeRespostas));
        comVinte.Count(static consulta => !NaoLeRespostas(consulta)).Should().Be(1);
        comDuasMil.Count(static consulta => !NaoLeRespostas(consulta)).Should().Be(2);
    }

    private static bool NaoLeRespostas(string consulta) =>
        consulta != $"{nameof(ILeitorDasRespostasDasInscricoes)}.{nameof(ILeitorDasRespostasDasInscricoes.LerAsync)}";

    // A modalidade não decide o público: é preciso ler a resposta de cada pessoa.
    private static async Task<List<string>> ConsultasComAsync(int pessoas)
    {
        CenarioDaIndicacao cenario = new();
        BancaDaEtapa banca = cenario.Banca("a", TipoDeBanca.AnaliseDocumental, Ppi);
        cenario.ComEtapas(cenario.EtapaPorCorOuRaca(1, banca));
        foreach (int indice in Enumerable.Range(0, pessoas))
        {
            if (indice == pessoas / 2) cenario.PublicarChamada();
            cenario.QueRespondeu(Ppi, "PARDA");
        }

        (await cenario.ListarAsync(banca.Id, incluirTotal: true)).Value!.Total.Should().Be(pessoas);
        return Consultas(cenario);
    }

    private static List<string> Consultas(CenarioDaIndicacao cenario) =>
    [
        .. new object[]
        {
            cenario.Chamadas, cenario.Convocacoes, cenario.Preenchimentos, cenario.Formas, cenario.Dados.Processos,
            cenario.Dados.Inscricoes, cenario.Dados.Respostas, cenario.Numeros, cenario.Identificacao,
        }.SelectMany(static leitura => leitura.ReceivedCalls()).Select(static chamada => chamada.GetMethodInfo())
            .Select(static metodo => $"{metodo.DeclaringType!.Name}.{metodo.Name}"),
    ];

    private static IEnumerable<Guid> Convocacoes(PaginaDeConvocacoesDaAnalise pagina) => pagina.Itens.Select(static item => item.ConvocacaoId);

    private static IEnumerable<Guid> NaOrdemDaLista(params ConvocacaoView[] convocacoes) =>
        convocacoes.Select(static convocacao => convocacao.Id).Order();

    private IEnumerable<Guid> InscricoesDoUltimoRegistro() => (IReadOnlyCollection<Guid>)_cenario.Verificador.ReceivedCalls()
        .Last(static chamada => chamada.GetMethodInfo().Name == nameof(IVerificadorDeAcesso.RegistrarParaCadaAsync)
            && (string)chamada.GetArguments()[1]! == ResourceTiposSelecao.Inscricao)
        .GetArguments()[2]!;

    private ConvocacaoView EmOutraChamada(string? faseChave = null, Guid? inscricaoId = null)
    {
        _cenario.PublicarChamada(faseChave);
        return _cenario.QueEnviou(Ppi, inscricaoId);
    }

    // A versão seguinte do edital acrescenta a entrevista; as chamadas já publicadas seguem a anterior.
    private BancaDaEtapa PublicarComEntrevista(BancaDaEtapa documental)
    {
        BancaDaEtapa entrevista = _cenario.Banca("b", TipoDeBanca.Entrevista, Ppi);
        _cenario.ComEtapas(CenarioDaIndicacao.Etapa(1, documental), CenarioDaIndicacao.Etapa(2, entrevista));
        return entrevista;
    }

    private async Task CadaUmaFoiLidaUmaVezAsync(params ConvocacaoView[] deVersoesDiferentes)
    {
        foreach (ConvocacaoView convocacao in deVersoesDiferentes)
        {
            await _cenario.Dados.Processos.Received(1).ObterVersaoDoProcessoAsync(
                _cenario.ProcessoId, convocacao.VersaoConfiguracaoId, Arg.Any<CancellationToken>());
        }
    }

    private BancaDaEtapa ComUmaAnalise()
    {
        BancaDaEtapa banca = _cenario.Banca("a", TipoDeBanca.AnaliseDocumental, Ppi);
        _cenario.ComEtapas(CenarioDaIndicacao.Etapa(1, banca));
        return banca;
    }
}
