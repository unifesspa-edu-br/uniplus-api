namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.IndicacaoDaBanca;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Infrastructure.Core.Pagination;
using Unifesspa.UniPlus.Ingresso.Contracts;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.OfertasDeCurso;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.DTOs.IndicacaoDaBanca;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Queries.IndicacaoDaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class ConsultaDasConvocacoesDaAnaliseTests
{
    private const string Ppi = "LB_PPI";
    private const string Pcd = "LI_PCD";
    private readonly CenarioDaIndicacao _cenario = new();

    [Theory(DisplayName = "A relação traz todas as pessoas que passam pela análise, cada uma na sua situação")]
    [InlineData(FormaDeEncaminhamento.Manual, SituacaoNaAnalise.EsperaIndicacao)]
    [InlineData(FormaDeEncaminhamento.Automatica, SituacaoNaAnalise.EsperaDistribuicao)]
    [InlineData(null, SituacaoNaAnalise.EsperaIndicacao)]
    public async Task Listar_EmCadaModo_TrazCadaSituacao(FormaDeEncaminhamento? modo, SituacaoNaAnalise deQuemEspera)
    {
        BancaDaEtapa banca = Documental("a", Ppi);
        _cenario.ComEtapas(_cenario.EtapaPorCorOuRaca(1, banca));
        (ConvocacaoView comBanca, ConvocacaoView semEnvio, ConvocacaoView semDado, ConvocacaoView esperando) =
            await UmaEmCadaSituacaoAsync(banca, modo);

        PaginaDeConvocacoesDaAnalise pagina = (await _cenario.ListarAsync(banca.Id)).Value!;

        pagina.Itens.Should().BeEquivalentTo(
        [
            Item(comBanca, SituacaoNaAnalise.ComBanca, new(banca.Id, 1)), Item(semEnvio, SituacaoNaAnalise.EnvioNaoConcluido),
            Item(semDado, SituacaoNaAnalise.DadoAusenteNaInscricao), Item(esperando, deQuemEspera),
        ]);
        pagina.Itens.Select(static item => item.ConvocacaoId).Should().BeInAscendingOrder();
        await DeveTerRegistradoAsync([.. new[] { comBanca, semEnvio, semDado, esperando }.OrderBy(static convocacao => convocacao.Id)]);
    }

    [Fact(DisplayName = "A banca da pessoa vem com a posição dela entre as bancas da análise")]
    public async Task Listar_ComBanca_TrazOIdentificadorEONumero()
    {
        (BancaDaEtapa primeira, BancaDaEtapa segunda) = DuasDocumentais();
        ConvocacaoView pessoa = _cenario.QueEnviou(Ppi);
        await _cenario.IndicarAsync(primeira.Id, segunda.Id, pessoa.Id);

        PaginaDeConvocacoesDaAnalise pagina = (await _cenario.ListarAsync(primeira.Id)).Value!;

        pagina.Itens.Should().Equal(Item(pessoa, SituacaoNaAnalise.ComBanca, new(segunda.Id, 2)));
    }

    [Fact(DisplayName = "Com uma banca do edital e uma cadastrada na mesma análise, cada pessoa vem com a sua, e a cadastrada é a de número 2")]
    public async Task Listar_ComBancaCadastrada_TrazABancaDeCadaPessoa()
    {
        BancaDaEtapa doEdital = Documental("a", Ppi);
        _cenario.ComEtapas(CenarioDaIndicacao.Etapa(1, doEdital));
        Guid cadastrada = _cenario.Cadastrar(doEdital);
        ConvocacaoView naDoEdital = _cenario.QueEnviou(Ppi);
        ConvocacaoView naCadastrada = _cenario.QueEnviou(Ppi);
        await _cenario.IndicarAsync(doEdital.Id, doEdital.Id, naDoEdital.Id);
        await _cenario.IndicarAsync(doEdital.Id, cadastrada, naCadastrada.Id);

        PaginaDeConvocacoesDaAnalise pagina = (await _cenario.ListarAsync(doEdital.Id)).Value!;

        pagina.Itens.Should().BeEquivalentTo([Item(naDoEdital, SituacaoNaAnalise.ComBanca, new(doEdital.Id, 1)),
            Item(naCadastrada, SituacaoNaAnalise.ComBanca, new(cadastrada, 2))]);
    }

    [Fact(DisplayName = "Sem ninguém a mostrar, não há registro de acesso")]
    public async Task Listar_SemPessoas_NaoRegistra()
    {
        (BancaDaEtapa primeira, _) = DuasDocumentais();

        PaginaDeConvocacoesDaAnalise pagina = (await _cenario.ListarAsync(primeira.Id)).Value!;

        pagina.Itens.Should().BeEmpty();
        pagina.Proximo.Should().BeNull();
        await _cenario.Verificador.DidNotReceiveWithAnyArgs().RegistrarParaCadaAsync(default!, default!, default!, default, default);
    }

    [Fact(DisplayName = "A análise que o edital não tem é recusada no campo")]
    public async Task Listar_AnaliseInexistente_Recusa()
    {
        DuasDocumentais();

        Result<PaginaDeConvocacoesDaAnalise> lista = await _cenario.ListarAsync(Guid.CreateVersion7());

        Recusas(lista).Should().Equal(("analiseId", IndicacaoDaBancaErrorCodes.AnaliseInexistente));
    }

    [Fact(DisplayName = "As recusas do pedido saem juntas, e nenhuma pessoa é lida")]
    public async Task Listar_PedidoComVariosErros_RecusaTodosJuntos()
    {
        DuasDocumentais();
        _cenario.QueEnviou(Ppi);

        Result<PaginaDeConvocacoesDaAnalise> lista = await _cenario.ListarAsync(null, filtros: TudoErrado());

        Recusas(lista).Should().Equal(
            ("busca", AvaliacaoDaConvocacaoErrorCodes.TermoDaBuscaInvalido),
            ("situacao", IndicacaoDaBancaErrorCodes.FiltroDeSituacaoInvalido),
            ("curso", CodigosDeValidacao.Tamanho),
            ("cidadeDoLocalDeOferta", CodigosDeValidacao.Tamanho),
            ("analiseId", CodigosDeValidacao.Obrigatorio));
        await _cenario.Convocacoes.DidNotReceiveWithAnyArgs().DasChamadasAsync(default!, default);
    }

    [Fact(DisplayName = "Com duas documentais de modalidades diferentes, a relação de cada análise traz só quem ela atende")]
    public async Task Listar_DuasDocumentaisDeModalidadesDiferentes_SeparaAsPessoas()
    {
        BancaDaEtapa[] ppi = [Documental("ppi_a", Ppi), Documental("ppi_b", Ppi)];
        BancaDaEtapa[] pcd = [Documental("pcd_a", Pcd), Documental("pcd_b", Pcd)];
        _cenario.ComEtapas(CenarioDaIndicacao.Etapa(1, [.. ppi, .. pcd]));
        ConvocacaoView daPpi = _cenario.QueEnviou(Ppi);
        ConvocacaoView daPcd = _cenario.QueEnviou(Pcd);

        PaginaDeConvocacoesDaAnalise naPpi = (await _cenario.ListarAsync(ppi[0].Id)).Value!;
        PaginaDeConvocacoesDaAnalise naPcd = (await _cenario.ListarAsync(pcd[0].Id)).Value!;

        naPpi.Itens.Select(static item => item.ConvocacaoId).Should().Equal(daPpi.Id);
        naPcd.Itens.Select(static item => item.ConvocacaoId).Should().Equal(daPcd.Id);
    }

    [Fact(DisplayName = "A página seguinte continua de onde a anterior parou, e a continuação não vale para outra análise")]
    public async Task Listar_EmPaginas_ContinuaESoNaMesmaAnalise()
    {
        (BancaDaEtapa[] documentais, BancaDaEtapa[] entrevistas) = DocumentaisEEntrevistas();
        ConvocacaoView[] ordem = [.. new[] { _cenario.QueEnviou(Ppi), _cenario.QueEnviou(Ppi) }.OrderBy(static c => c.Id)];

        PaginaDeConvocacoesDaAnalise primeira = (await _cenario.ListarAsync(documentais[0].Id, limite: 1)).Value!;
        PaginaDeConvocacoesDaAnalise segunda = (await _cenario.ListarAsync(documentais[0].Id, limite: 1, primeira.Proximo)).Value!;
        Func<Task> emOutraAnalise = () => _cenario.ListarAsync(entrevistas[0].Id, limite: 1, primeira.Proximo);

        primeira.Itens.Concat(segunda.Itens).Select(static item => item.ConvocacaoId).Should().Equal(ordem.Select(static c => c.Id));
        segunda.Proximo.Should().BeNull();
        await emOutraAnalise.Should().ThrowAsync<CursorAnchorMismatchException>();
    }

    [Fact(DisplayName = "Quando o registro de acesso não é gravado, a relação não é entregue e nenhum número é lido")]
    public async Task Listar_RegistroNaoGravado_NaoEntrega()
    {
        (BancaDaEtapa primeira, _) = DuasDocumentais();
        _cenario.QueEnviou(Ppi);
        FalharRegistro();

        Func<Task> listar = () => _cenario.ListarAsync(primeira.Id);

        await listar.Should().ThrowAsync<RegistroDeAcessoNaoGravadoException>();
        _cenario.Numeros.ReceivedCalls().Should().BeEmpty();
        _cenario.Identificacao.ReceivedCalls().Should().BeEmpty();
    }

    [Fact(DisplayName = "O texto do pedido, da linha e da página não traz o que foi procurado nem a pessoa")]
    public async Task ToString_PedidoELinha_NaoTrazemDados()
    {
        (BancaDaEtapa primeira, _) = DuasDocumentais();
        _cenario.QueEnviou(Ppi);
        FiltrosPedidosDasConvocacoes filtros = new() { AnaliseId = primeira.Id, Curso = "Medicina" };

        PaginaDeConvocacoesDaAnalise pagina = (await _cenario.ListarAsync(primeira.Id, filtros: filtros)).Value!;

        filtros.ToString().Should().Be(nameof(FiltrosPedidosDasConvocacoes));
        pagina.Itens[0].ToString().Should().Be(nameof(ConvocacaoDaAnaliseDto));
        pagina.ToString().Should().Be(nameof(PaginaDeConvocacoesDaAnalise));
    }

    private static FiltrosPedidosDasConvocacoes TudoErrado() => new()
    {
        Busca = "ab",
        Situacao = "OUTRA",
        Curso = new string('a', CopiaDaOfertaDeCurso.TamanhoMaximoDoNomeDoCurso + 1),
        CidadeDoLocalDeOferta = new string('a', CopiaDaOfertaDeCurso.TamanhoMaximoDaCidade + 1),
    };

    private static IEnumerable<(string? Campo, string Codigo)> Recusas(Result<PaginaDeConvocacoesDaAnalise> lista) =>
        lista.Errors.Select(static erro => (erro.Field, erro.Error.Code));

    // Quem já tem banca deixou de passar pela condição, e continua na relação.
    private async Task<(ConvocacaoView ComBanca, ConvocacaoView SemEnvio, ConvocacaoView SemDado, ConvocacaoView Esperando)>
        UmaEmCadaSituacaoAsync(BancaDaEtapa banca, FormaDeEncaminhamento? modo)
    {
        ConvocacaoView comBanca = _cenario.QueRespondeu(Ppi, "PARDA");
        await _cenario.IndicarAsync(banca.Id, banca.Id, comBanca.Id);
        _cenario.CorOuRacaPassaASer(comBanca, "BRANCA");
        ConvocacaoView semEnvio = _cenario.Convocada(Ppi);
        _cenario.CorOuRacaPassaASer(semEnvio, "PARDA");
        _cenario.QueRespondeu(Ppi, "BRANCA");
        DefinirModo(modo);
        return (comBanca, semEnvio, _cenario.Convocada(Ppi), _cenario.QueRespondeu(Ppi, "PARDA"));
    }

    private void DefinirModo(FormaDeEncaminhamento? modo)
    {
        if (modo is { } definido) _cenario.ComModo(definido);
        else _cenario.SemModoDefinido();
    }

    private Task DeveTerRegistradoAsync(ConvocacaoView[] exibidas) => _cenario.Verificador.Received(1).RegistrarParaCadaAsync(
        Arg.Any<DecisaoPermitida>(), ResourceTiposSelecao.Inscricao,
        Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.SequenceEqual(exibidas.Select(c => c.InscricaoId))), true, Arg.Any<CancellationToken>());

    private (BancaDaEtapa[] Documentais, BancaDaEtapa[] Entrevistas) DocumentaisEEntrevistas()
    {
        BancaDaEtapa[] documentais = [Documental("a", Ppi), Documental("b", Ppi)];
        BancaDaEtapa[] entrevistas = [_cenario.Banca("c", TipoDeBanca.Entrevista, Ppi), _cenario.Banca("d", TipoDeBanca.Entrevista, Ppi)];
        _cenario.ComEtapas(CenarioDaIndicacao.Etapa(1, documentais), CenarioDaIndicacao.Etapa(2, entrevistas));
        return (documentais, entrevistas);
    }

    private ConvocacaoDaAnaliseDto Item(
        ConvocacaoView convocacao, SituacaoNaAnalise situacao, BancaDaConvocacaoDto? banca = null) => new()
        {
            ConvocacaoId = convocacao.Id,
            NumeroInscricao = CenarioDaIndicacao.Numero(convocacao.InscricaoId),
            Modalidade = new(convocacao.GrupoDeVagasDeOrigem.ModalidadeCodigo, convocacao.GrupoDeVagasDeOrigem.ModalidadeNome),
            Curso = "Medicina",
            CidadeDoLocalDeOferta = "Marabá",
            Chamada = new(_cenario.ChamadaAtual.ChamadaId, _cenario.ChamadaAtual.Numero),
            Situacao = CodigoComRotulo<SituacaoNaAnalise>.De(situacao),
            Banca = banca,
            MotivosDaEsperaPorEntrevista = [],
            MotivosParaRemarcarEntrevista = [],
        };

    private void FalharRegistro() =>
        _cenario.Verificador.RegistrarParaCadaAsync(default!, default!, default!, default, default)
            .ReturnsForAnyArgs(Task.FromException(new RegistroDeAcessoNaoGravadoException(new InvalidOperationException("broker"))));

    private BancaDaEtapa Documental(string chave, string modalidade) =>
        _cenario.Banca(chave, TipoDeBanca.AnaliseDocumental, modalidade);

    private (BancaDaEtapa Primeira, BancaDaEtapa Segunda) DuasDocumentais()
    {
        BancaDaEtapa a = Documental("a", Ppi);
        BancaDaEtapa b = Documental("b", Ppi);
        _cenario.ComEtapas(CenarioDaIndicacao.Etapa(1, a, b));
        return (a, b);
    }
}
