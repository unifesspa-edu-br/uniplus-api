namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.ResultadoDaChamada;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Ingresso.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Commands.AtosDoProcesso;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.ResultadoDaChamada;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class JulgamentosDoDefinitivoDaChamadaTests
{
    private readonly CenarioDaPublicacaoDoResultadoDaChamada _cenario = new(comDefinitivo: true);
    private readonly ChamadaPublicadaView _chamada;

    public JulgamentosDoDefinitivoDaChamadaTests()
    {
        VersaoConfiguracao versao = _cenario.PublicarVersao();
        _chamada = _cenario.Chamadas.Chamar(versao);
        _cenario.Chamadas.Agora = _cenario.Chamadas.Agora.AddDays(2);
    }

    [Fact(DisplayName = "Os julgamentos dos dois ciclos integram o definitivo")]
    public async Task Preparar_DoisCiclos_IncluiJulgamentosDosDoisCiclos()
    {
        (Guid anterior, Guid atual) = _cenario.Chamadas.PublicarDoisCiclos(_cenario.Habilitacao, _chamada);
        IReadOnlyList<AtoDoProcesso> atos = await AtosAsync();
        PrazoDeRecurso[] prazos = [Prazo(atos.Single(ato => ato.Id == anterior)), Prazo(atos.Single(ato => ato.Id == atual))];
        ResponderPrazos(prazos);
        JulgamentoComposto[] julgamentos = [CriarJulgamento(), CriarJulgamento()];
        ResponderJulgamentosPorPrazo(prazos.Zip(julgamentos).ToDictionary(par => par.First.Id, par => par.Second));
        Result<AtoAPublicar> resultado = await _cenario.PrepararDefinitivoAsync(_chamada);
        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        resultado.Value!.JulgamentosCompostos.Should().BeEquivalentTo(julgamentos);
        await ConferirPrazosAsync(prazos);
    }

    [Fact(DisplayName = "O julgamento entra pelo prazo do recurso sem ler as linhas de resultado")]
    public async Task Preparar_JulgamentoDoPrazo_IncluiSemLerLinhasDeResultado()
    {
        PrazoDeRecurso prazo = await PublicarComPrazoAsync(_chamada);
        ResponderPrazos([prazo]);
        JulgamentoComposto julgamento = CriarJulgamento();
        ResponderJulgamento([prazo.Id], julgamento);
        Result<AtoAPublicar> resultado = await _cenario.PrepararDefinitivoAsync(_chamada);
        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        resultado.Value!.JulgamentosCompostos.Should().Equal(julgamento);
        await ConferirPrazosAsync([prazo]);
        await _cenario.Resultados.DidNotReceiveWithAnyArgs().ListarDoAtoAsync(default, default, default!, default);
    }

    [Fact(DisplayName = "O prazo de outra chamada não é consultado")]
    public async Task Preparar_PreliminarDeOutraChamada_NaoConsultaSeuPrazo()
    {
        PrazoDeRecurso prazo = await PublicarComPrazoAsync(_chamada);
        ChamadaPublicadaView outra = _cenario.Chamadas.Chamar(_cenario.PublicarVersao(), 2);
        PrazoDeRecurso outro = await PublicarComPrazoAsync(outra);
        ResponderPrazos([prazo, outro]);
        JulgamentoComposto julgamento = ResponderJulgamento([prazo.Id]);
        Result<AtoAPublicar> resultado = await _cenario.PrepararDefinitivoAsync(_chamada);
        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        resultado.Value!.JulgamentosCompostos.Should().Equal(julgamento);
        await ConferirPrazosAsync([prazo]);
    }

    [Fact(DisplayName = "O prazo de outro resultado não é consultado")]
    public async Task Preparar_OutroResultado_NaoConsultaSeuPrazo()
    {
        PrazoDeRecurso prazo = await PublicarComPrazoAsync(_chamada);
        AtoDoProcesso outro = AtoDoProcesso.Registrar(new NovoAtoDoProcesso(
            Guid.CreateVersion7(), _cenario.ProcessoId, "OUTRO_RESULTADO", "Outro resultado", "8/2026", new DateOnly(2026, 3, 10),
            "Responsável", "cga", "processo-de-teste", Guid.CreateVersion7(), []), _cenario.Chamadas.Agora.AddDays(-1)).Value!;
        ResponderPrazos([prazo, Prazo(outro)]);
        JulgamentoComposto julgamento = ResponderJulgamento([prazo.Id]);
        Result<AtoAPublicar> resultado = await _cenario.PrepararDefinitivoAsync(_chamada);
        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        resultado.Value!.JulgamentosCompostos.Should().Equal(julgamento);
        await ConferirPrazosAsync([prazo]);
    }

    [Fact(DisplayName = "A correção documental preserva o prazo original e inclui seu julgamento")]
    public async Task Preparar_PreliminarCorrigido_ConsultaPrazoOriginal()
    {
        PrazoDeRecurso prazo = await PublicarComPrazoAsync(_chamada);
        AtoDoProcesso original = (await AtosAsync()).Single(ato => ato.Id == prazo.AtoId);
        AtoDoProcesso correcao = CriarCorrecao(original);
        _cenario.Chamadas.Atos.ListarDoProcessoAsync(_cenario.ProcessoId, Arg.Any<CancellationToken>()).Returns([original, correcao]);
        ResponderPrazos([prazo]);
        JulgamentoComposto julgamento = ResponderJulgamento([prazo.Id]);
        Result<AtoAPublicar> resultado = await _cenario.PrepararDefinitivoAsync(_chamada);
        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        resultado.Value!.JulgamentosCompostos.Should().Equal(julgamento);
        await ConferirPrazosAsync([prazo]);
    }

    private AtoDoProcesso CriarCorrecao(AtoDoProcesso original) => AtoDoProcesso.Registrar(new NovoAtoDoProcesso(
        Guid.CreateVersion7(), _cenario.ProcessoId, "RESULTADO", "Resultado", "6/2026", new DateOnly(2026, 3, 10),
        "Responsável", "cga", "processo-de-teste", Guid.CreateVersion7(), [],
        PublicacaoDoItem: PublicacaoDoItemDoEdital.Correcao(IdentidadeDoItemDoEdital.DaFase(_cenario.Habilitacao,
            _cenario.Habilitacao.Produtos.Single(produto => produto.Papel == PapelDaPublicacaoPrevista.Preliminar))),
        AtoCorrigidoId: original.Id, MotivoDaCorrecao: "Correção do resultado"), _cenario.Chamadas.Agora).Value!;

    private JulgamentoComposto CriarJulgamento()
    {
        DecisaoContestada decisao = DecisaoContestada.Criar(LugarDaDecisao.DaFase(_cenario.Habilitacao.TipoFaseOrigemId),
            TipoMotivoDeDecisao.AnaliseDocumental, alvo: null, _chamada.ChamadaId);
        JulgamentoDeRecurso decidido = RecursoFavoravelDeTeste.Decidir(_cenario.ProcessoId, Guid.CreateVersion7(), decisao);
        return new(decidido.InscricaoId, decidido.Id);
    }

    private async Task<PrazoDeRecurso> PublicarComPrazoAsync(ChamadaPublicadaView chamada)
    {
        _cenario.Chamadas.PublicarResultado(_cenario.Habilitacao, chamada);
        return Prazo((await AtosAsync()).Single(ato => ato.PublicacaoComContexto?.Contexto?.ChamadaId == chamada.ChamadaId));
    }

    private async Task<IReadOnlyList<AtoDoProcesso>> AtosAsync() =>
        await _cenario.Chamadas.Atos.ListarDoProcessoAsync(_cenario.ProcessoId, CancellationToken.None);

    private PrazoDeRecurso Prazo(AtoDoProcesso ato) => PrazoDeRecurso.Abrir(ato, Guid.CreateVersion7(),
        new PeriodoDoPrazoDeRecurso(ato.PublicadoEm, ato.PublicadoEm.AddMinutes(1), _cenario.Chamadas.Agora));

    private void ResponderPrazos(PrazoDeRecurso[] prazos) =>
        _cenario.Prazos.ListarDoProcessoAsync(_cenario.ProcessoId, Arg.Any<CancellationToken>()).Returns(prazos);

    private void ResponderJulgamentosPorPrazo(Dictionary<Guid, JulgamentoComposto> julgamentos) =>
        _cenario.JulgamentosDoDefinitivo.ListarDecididosDosPrazosAsync(
            Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(chamada => chamada.ArgAt<IReadOnlyCollection<Guid>>(0)
                .Where(julgamentos.ContainsKey)
                .Select(id => (julgamentos[id].InscricaoId, julgamentos[id].JulgamentoId, (Guid?)_chamada.ChamadaId))
                .ToArray());

    private JulgamentoComposto ResponderJulgamento(Guid[] prazos, JulgamentoComposto? composto = null)
    {
        JulgamentoComposto julgamento = composto ?? new(Guid.CreateVersion7(), Guid.CreateVersion7());
        _cenario.JulgamentosDoDefinitivo.ListarDecididosDosPrazosAsync(
            Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.Count == prazos.Length && prazos.All(ids.Contains)), Arg.Any<CancellationToken>())
            .Returns([(julgamento.InscricaoId, julgamento.JulgamentoId, _chamada.ChamadaId)]);
        return julgamento;
    }

    private async Task ConferirPrazosAsync(PrazoDeRecurso[] prazos) =>
        await _cenario.JulgamentosDoDefinitivo.Received(1).ListarDecididosDosPrazosAsync(
            Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.Count == prazos.Length && prazos.All(prazo => ids.Contains(prazo.Id))),
            Arg.Any<CancellationToken>());
}
