namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.ResultadoDaChamada;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Ingresso.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Queries.ProdutosPrevistos;
using Unifesspa.UniPlus.Selecao.Application.Services.ResultadoDaChamada;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class ConferenciaDosPreliminaresDoDefinitivoDaChamadaTests
{
    private readonly CenarioDaPublicacaoDoResultadoDaChamada _cenario = new(comDefinitivo: true);
    private readonly ChamadaPublicadaView _chamada;
    private readonly VersaoConfiguracao _versao;

    public ConferenciaDosPreliminaresDoDefinitivoDaChamadaTests()
    {
        _versao = _cenario.PublicarVersao();
        _chamada = _cenario.Chamadas.Chamar(_versao);
        _cenario.Chamadas.Agora = _cenario.Chamadas.Agora.AddDays(2);
    }

    [Fact]
    public async Task Conferir_PreliminarAusente_DevolveRecusaDaPreparacao()
    {
        ResultadoDaConferenciaDosPreliminares resultado = await ConferirAsync();
        resultado.Recusas.Select(Descricao).Should().Equal((AtoDoProcessoErrorCodes.PreliminarNaoPublicado, "O resultado preliminar ainda não foi publicado."));
        resultado.PublicacoesOriginaisPorPreliminar.Should().ContainSingle().Which.Should().BeEmpty();
        resultado.PublicacoesVigentes.Should().Equal((AtoDoProcesso?)null);
        (await _cenario.PrepararDefinitivoAsync(_chamada)).Errors.Select(Descricao).Should().Equal(resultado.Recusas.Select(Descricao));
    }

    [Fact]
    public async Task Conferir_NovoCicloSemPublicacao_DevolveRecusaDaPreparacao()
    {
        AtoDoProcesso original = await PublicarPreliminarAsync();
        _cenario.Chamadas.DeclararNovoPreliminar(_cenario.Habilitacao);
        ResultadoDaConferenciaDosPreliminares resultado = await ConferirAsync();
        resultado.Recusas.Select(Descricao).Should().Equal((AtoDoProcessoErrorCodes.PreliminarNaoPublicado,
            "Depois de esta chamada publicar o resultado preliminar, uma retificação do edital declarou um resultado preliminar novo. O definitivo desta chamada não pode ser publicado."));
        resultado.PublicacoesOriginaisPorPreliminar.Should().ContainSingle().Which.Should().Equal(original);
        resultado.PublicacoesVigentes.Should().Equal((AtoDoProcesso?)null);
        (await _cenario.PrepararDefinitivoAsync(_chamada)).Errors.Select(Descricao).Should().Equal(resultado.Recusas.Select(Descricao));
    }

    [Fact]
    public async Task Conferir_PrazoNaoRegistrado_DevolveRecusaDaPreparacao()
    {
        await PublicarPreliminarAsync();
        ResultadoDaConferenciaDosPreliminares resultado = await ConferirAsync();
        resultado.Recusas.Select(Descricao).Should().Equal((AtoDoProcessoErrorCodes.PrazoDeRecursoNaoRegistrado,
            "O edital prevê recurso contra o resultado preliminar, mas o prazo não foi registrado quando ele foi publicado. Para continuar, retifique o edital pedindo novo resultado preliminar e publique esse resultado. O definitivo poderá sair depois do novo prazo de recurso e dos julgamentos."));
        (await _cenario.PrepararDefinitivoAsync(_chamada)).Errors.Select(Descricao).Should().Equal(resultado.Recusas.Select(Descricao));
    }

    [Fact]
    public async Task Conferir_PrazoAbertoERecursoSemJulgamento_DevolveRecusasNaOrdem()
    {
        AtoDoProcesso original = await PublicarPreliminarAsync();
        PrazoDeRecurso prazo = ComPrazo(original, _cenario.Chamadas.Agora.AddHours(1));
        _cenario.Julgamentos.ContarRecursosSemDecisaoPorPrazoAsync(_cenario.ProcessoId, Arg.Any<CancellationToken>())
            .Returns(new Dictionary<Guid, int> { [prazo.Id] = 1 });
        ResultadoDaConferenciaDosPreliminares resultado = await ConferirAsync();
        resultado.Recusas.Select(Descricao).Should().Equal(
            (AtoDoProcessoErrorCodes.PrazoDeRecursoAberto, "O prazo de recurso contra o resultado preliminar ainda não terminou. O definitivo só pode ser publicado depois do fim do prazo."),
            (AtoDoProcessoErrorCodes.RecursosSemJulgamento, "Falta julgar 1 recurso contra o resultado preliminar. O definitivo só pode ser publicado depois que ele for julgado."));
        (await _cenario.PrepararDefinitivoAsync(_chamada)).Errors.Select(Descricao).Should().Equal(resultado.Recusas.Select(Descricao));
    }

    [Fact]
    public async Task Conferir_PrazoExatamenteEncerradoSemRecurso_DevolvePublicacao()
    {
        AtoDoProcesso original = await PublicarPreliminarAsync();
        ComPrazo(original, _cenario.Chamadas.Agora);
        ResultadoDaConferenciaDosPreliminares resultado = await ConferirAsync();
        resultado.Recusas.Should().BeEmpty();
        resultado.PublicacoesOriginaisPorPreliminar.Should().ContainSingle().Which.Should().Equal(original);
        resultado.PublicacoesVigentes.Should().Equal(original);
    }

    [Fact]
    public async Task Conferir_DoisCiclosComRecusas_ReuneNaOrdemEDevolvePublicacoes()
    {
        (Guid anterior, Guid atual) = _cenario.Chamadas.PublicarDoisCiclos(_cenario.Habilitacao, _chamada);
        AtoDoProcesso[] atos = [.. await _cenario.Chamadas.Atos.ListarDoProcessoAsync(_cenario.ProcessoId, CancellationToken.None)];
        PrazoDeRecurso prazo = ComPrazo(atos.Single(ato => ato.Id == anterior), _cenario.Chamadas.Agora.AddHours(1));
        _cenario.Julgamentos.ContarRecursosSemDecisaoPorPrazoAsync(_cenario.ProcessoId, Arg.Any<CancellationToken>())
            .Returns(new Dictionary<Guid, int> { [prazo.Id] = 1 });
        ResultadoDaConferenciaDosPreliminares resultado = await ConferirAsync();
        ConferirTresRecusas(resultado.Recusas);
        resultado.PublicacoesOriginaisPorPreliminar.Should().ContainSingle().Which.Select(ato => ato.Id).Should().Equal(anterior, atual);
        resultado.PublicacoesVigentes.Select(ato => ato!.Id).Should().Equal(atual);
        (await _cenario.PrepararDefinitivoAsync(_chamada)).Errors.Select(Descricao).Should().Equal(resultado.Recusas.Select(Descricao));
    }

    [Fact]
    public async Task Conferir_PreliminarCorrigido_DevolveOriginalDoCiclo()
    {
        AtoDoProcesso original = await PublicarPreliminarAsync();
        AtoDoProcesso correcao = AtoDoProcesso.Registrar(new NovoAtoDoProcesso(
            Guid.CreateVersion7(), _cenario.ProcessoId, "RESULTADO", "Resultado", "6/2026", new DateOnly(2026, 3, 10),
            "Responsável", "cga", "processo-de-teste", Guid.CreateVersion7(), [],
            PublicacaoDoItem: PublicacaoDoItemDoEdital.Correcao(original.PublicacaoComContexto!.Item),
            AtoCorrigidoId: original.Id, MotivoDaCorrecao: "Correção do resultado"), _cenario.Chamadas.Agora).Value!;
        _cenario.Chamadas.Atos.ListarDoProcessoAsync(_cenario.ProcessoId, Arg.Any<CancellationToken>()).Returns([original, correcao]);
        ComPrazo(original, _cenario.Chamadas.Agora);
        ResultadoDaConferenciaDosPreliminares resultado = await ConferirAsync();
        resultado.Recusas.Should().BeEmpty();
        resultado.PublicacoesOriginaisPorPreliminar.Should().ContainSingle().Which.Should().Equal(original);
        resultado.PublicacoesVigentes.Should().Equal(original);
    }

    [Fact]
    public async Task Conferir_FalhaNaLeituraDosRecursos_DevolveErroCompleto()
    {
        await PublicarPreliminarAsync();
        Guid produto = _cenario.Habilitacao.Produtos.Single(p => p.Papel == PapelDaPublicacaoPrevista.Definitivo).Id;
        Result<ChamadaDoDefinitivoLocalizada> chamada = await _cenario.Chamadas.Localizacao().LocalizarDefinitivoAsync(
            _cenario.ProcessoId, _cenario.Habilitacao.Id, _chamada.ChamadaId, produto, _cenario.Chamadas.Agora, CancellationToken.None);
        Result<CiclosDosItensDoEdital> ciclos = await _cenario.Chamadas.Ciclos.LerAsync(
            _cenario.ProcessoId, chamada.Value!.Origem.NumeroDaVersaoVigente, CancellationToken.None);
        _cenario.Chamadas.TornarIlegivel(_versao);
        ResultadoDaConferenciaDosPreliminares resultado = await _cenario.ConferenciaDosPreliminares()
            .ConferirAsync(chamada.Value, ciclos.Value!, CancellationToken.None);
        resultado.Recusas.Select(Descricao).Should().Equal(("EnvelopeCodec.ConteudoInvalido", "O conteúdo congelado não pôde ser lido."));
    }

    private async Task<ResultadoDaConferenciaDosPreliminares> ConferirAsync()
    {
        Guid produto = _cenario.Habilitacao.Produtos.Single(p => p.Papel == PapelDaPublicacaoPrevista.Definitivo).Id;
        Result<ChamadaDoDefinitivoLocalizada> chamada = await _cenario.Chamadas.Localizacao().LocalizarDefinitivoAsync(
            _cenario.ProcessoId, _cenario.Habilitacao.Id, _chamada.ChamadaId, produto, _cenario.Chamadas.Agora, CancellationToken.None);
        Result<CiclosDosItensDoEdital> ciclos = await _cenario.Chamadas.Ciclos.LerAsync(
            _cenario.ProcessoId, chamada.Value!.Origem.NumeroDaVersaoVigente, CancellationToken.None);
        return await _cenario.ConferenciaDosPreliminares().ConferirAsync(chamada.Value, ciclos.Value!, CancellationToken.None);
    }

    private async Task<AtoDoProcesso> PublicarPreliminarAsync()
    {
        _cenario.Chamadas.PublicarResultado(_cenario.Habilitacao, _chamada);
        return (await _cenario.Chamadas.Atos.ListarDoProcessoAsync(_cenario.ProcessoId, CancellationToken.None))
            .Single(ato => ato.PublicacaoComContexto?.Contexto?.ChamadaId == _chamada.ChamadaId);
    }

    private PrazoDeRecurso ComPrazo(AtoDoProcesso ato, DateTimeOffset fim)
    {
        PrazoDeRecurso prazo = PrazoDeRecurso.Abrir(ato, Guid.CreateVersion7(),
            new PeriodoDoPrazoDeRecurso(ato.PublicadoEm, ato.PublicadoEm.AddMinutes(1), fim));
        _cenario.Prazos.ListarDoProcessoAsync(_cenario.ProcessoId, Arg.Any<CancellationToken>()).Returns([prazo]);
        return prazo;
    }

    private static (string Codigo, string Mensagem) Descricao(FieldError erro) => (erro.Error.Code, erro.Error.Message);

    private static void ConferirTresRecusas(IReadOnlyList<FieldError> recusas) => recusas.Select(Descricao).Should().Equal(
        (AtoDoProcessoErrorCodes.PrazoDeRecursoNaoRegistrado, "O edital prevê recurso contra o resultado preliminar, mas o prazo não foi registrado quando ele foi publicado. Para continuar, retifique o edital pedindo novo resultado preliminar e publique esse resultado. O definitivo poderá sair depois do novo prazo de recurso e dos julgamentos."),
        (AtoDoProcessoErrorCodes.PrazoDeRecursoAberto, "O prazo de recurso contra o resultado preliminar ainda não terminou. O definitivo só pode ser publicado depois do fim do prazo."),
        (AtoDoProcessoErrorCodes.RecursosSemJulgamento, "Falta julgar 1 recurso contra o resultado preliminar. O definitivo só pode ser publicado depois que ele for julgado."));
}
