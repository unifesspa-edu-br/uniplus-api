namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.Recursos;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Services.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;

public sealed class OrigemDoResultadoContestadoTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ContestaFaltaDeEnvio_ResultadoPublicado_DevolveOrigem(bool semEnvio)
    {
        HabilitacaoDoRecurso habilitacao = new(semEnvio: semEnvio);
        CenarioDoRecurso cenario = new(habilitacao: habilitacao);
        JulgamentoDeRecurso julgamento = await JulgamentoAsync(cenario, habilitacao);
        OrigemDoResultadoContestado origem = new(new(cenario.Recursos, cenario.Resultados, cenario.Documentos), habilitacao.Leitura);
        (await origem.ContestaFaltaDeEnvioAsync(julgamento, CancellationToken.None)).Value.Should().Be(semEnvio);
    }

    [Theory]
    [InlineData(false, TipoMotivoDeDecisao.AnaliseDocumental)]
    [InlineData(true, TipoMotivoDeDecisao.Classificacao)]
    public async Task ContestaFaltaDeEnvio_SemChamadaOuOutroTipo_NaoLeRecursos(bool chamada, TipoMotivoDeDecisao tipo)
    {
        IRecursosApresentados recursos = Substitute.For<IRecursosApresentados>();
        CenarioDoRecurso cenario = new();
        DecisaoContestada decisao = DecisaoContestada.Criar(LugarDaDecisao.DaFase(Guid.CreateVersion7()), tipo, null,
            chamada ? Guid.CreateVersion7() : null);
        JulgamentoDeRecurso julgamento = JulgamentoDeRecurso.Abrir(Guid.CreateVersion7(), Guid.CreateVersion7(), decisao, DateTimeOffset.UtcNow);
        HabilitacaoDoRecurso habilitacao = new();
        OrigemDoResultadoContestado origem = new(new(recursos, cenario.Resultados, cenario.Documentos), habilitacao.Leitura);
        (await origem.ContestaFaltaDeEnvioAsync(julgamento, CancellationToken.None)).Value.Should().BeFalse();
        await recursos.DidNotReceiveWithAnyArgs().ListarDasDecisoesAsync(default, default!, default);
    }

    [Fact]
    public async Task ContestaFaltaDeEnvio_LeituraDoPrazoFalha_RepassaErro()
    {
        HabilitacaoDoRecurso habilitacao = new();
        CenarioDoRecurso cenario = new(habilitacao: habilitacao);
        JulgamentoDeRecurso julgamento = await JulgamentoAsync(cenario, habilitacao);
        LeituraDosResultadosRecorriveis leitura = new(Substitute.For<IPrazoDeRecursoRepository>(),
            Substitute.For<IAtoDoProcessoRepository>(), cenario.Processos, new EnvelopeCodec());
        Result<bool> resultado = await new OrigemDoResultadoContestado(new(cenario.Recursos, leitura, cenario.Documentos), habilitacao.Leitura)
            .ContestaFaltaDeEnvioAsync(julgamento, CancellationToken.None);
        resultado.Error!.Code.Should().Be(RecursoErrorCodes.PrazoNaoEncontrado);
    }

    private static async Task<JulgamentoDeRecurso> JulgamentoAsync(CenarioDoRecurso cenario, HabilitacaoDoRecurso habilitacao)
    {
        DecisaoContestada contestada = DecisaoContestada.Criar(LugarDaDecisao.DaFase(Guid.CreateVersion7()),
            TipoMotivoDeDecisao.AnaliseDocumental, null, habilitacao.ChamadaId);
        ConteudoDoRecurso conteudo = ConteudoDoRecurso.Criar(new Dictionary<string, System.Text.Json.JsonElement>(),
            new Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>>(), []);
        RecursoApresentado recurso = RecursoApresentado.Criar(cenario.Prazo, new(cenario.Inscricao.Id, "000123", Guid.CreateVersion7()),
            new([contestada], conteudo), cenario.Relogio.GetUtcNow());
        await cenario.Recursos.AdicionarAsync(recurso);
        DecisaoContestadaNoRecurso decisao = recurso.Decisoes.Single();
        JulgamentoDeRecurso julgamento = JulgamentoDeRecurso.Abrir(recurso.ProcessoSeletivoId, recurso.InscricaoId, decisao.Decisao, recurso.ApresentadoEm);
        julgamento.Receber(decisao);
        return julgamento;
    }
}
