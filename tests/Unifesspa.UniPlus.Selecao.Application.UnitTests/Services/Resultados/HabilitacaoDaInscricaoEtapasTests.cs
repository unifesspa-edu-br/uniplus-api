namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.Resultados;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Resultados;
using Unifesspa.UniPlus.Selecao.Application.Services.Resultados;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed partial class HabilitacaoDaInscricaoTests
{
    [Fact]
    public async Task Consultar_ClassificacaoEHabilitacao_LeAtosUmaUnicaVez()
    {
        Cenario cenario = new();
        cenario.PublicarClassificacao();

        Result<IReadOnlyList<ResultadoDaInscricaoDto>> resultado = await cenario.Consultar();

        resultado.Value.Should().HaveCount(2);
        await cenario.Atos.Received(1).ListarDoProcessoAsync(cenario.ProcessoId, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Consultar_ClassificacaoEHabilitacaoComMesmaVersao_LeVersaoUmaVez()
    {
        Cenario cenario = new();
        cenario.PublicarClassificacaoNaMesmaData();

        Result<IReadOnlyList<ResultadoDaInscricaoDto>> resultado = await cenario.Consultar();

        resultado.Value.Should().HaveCount(2);
        await cenario.Processos.Received(1).ObterVersaoVigenteAsync(cenario.ProcessoId, CenarioDosResultados.PublicadoEm, Arg.Any<CancellationToken>());
        await cenario.Processos.DidNotReceive().ObterVersaoDoProcessoAsync(cenario.ProcessoId, cenario.VersaoId, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Listar_SemEnvioComDuasEtapas_RetornaSomenteMotivoDaEtapaPublicada()
    {
        Cenario cenario = new(publicarEtapa: true);
        cenario.MotivoNaEtapaPublicada("FALTA_NA_PUBLICADA");
        cenario.SemEnvioNaEtapa("FALTA_NA_OUTRA");

        AnaliseDaHabilitacao analise = (await cenario.Listar()).Single().Analises.Single();

        analise.Motivos.Select(static motivo => motivo.Codigo).Should().Equal("FALTA_NA_PUBLICADA");
    }

    [Fact]
    public async Task Listar_DoisAtosDaMesmaChamada_LeComprovantesUmaVez()
    {
        Cenario cenario = new();
        await cenario.ParecerComDocumentoDaFamilia(false);
        cenario.AdicionarAtoDaMesmaChamada();

        IReadOnlyList<HabilitacaoPublicada> resultados = await cenario.Listar();

        resultados.Should().HaveCount(2);
        resultados.Should().OnlyContain(r => r.Analises.Single().Motivos.Single().Documento!.Pessoa == HabilitacaoDoRecurso.NomeInventado);
        await cenario.ConferirLeituraDosComprovantes();
    }

    private sealed partial class Cenario
    {
        private HabilitacaoDoRecurso? _habilitacao;

        internal void AdicionarAtoDaMesmaChamada()
        {
            PublicacaoDoItemDoEdital publicacao = PublicacaoDoItemDoEdital.Original(_ato.PublicacaoComContexto!.Item, 2,
                publicacaoSubstituidaId: _ato.Id, contexto: new(_ato.OcorrenciaDaPublicacao!.ChamadaId!.Value, _base.Versao.Id));
            AtoDoProcesso ato = AtoDoProcesso.Registrar(new NovoAtoDoProcesso(Guid.NewGuid(), _base.ProcessoId, "RESULTADO", "Resultado", null,
                new DateOnly(2026, 1, 1), "Responsável", "unidade", "processo", Guid.NewGuid(), [], publicacao, null, null),
                CenarioDosResultados.PublicadoEm).Value!;
            _atos.ListarDoProcessoAsync(_base.ProcessoId, Arg.Any<CancellationToken>()).Returns([_ato, ato]);
            _resultados.ListarDaInscricaoAsync(_base.ProcessoId, _base.Inscricao.Id, Arg.Any<CancellationToken>()).Returns([
                new(_ato.Id, _base.Inscricao.Id, OrigemDoResultadoDaAvaliacao.SemEnvio, null),
                new(ato.Id, _base.Inscricao.Id, OrigemDoResultadoDaAvaliacao.SemEnvio, null)]);
        }

        internal async Task ConferirLeituraDosComprovantes() => await _habilitacao!.Comprovantes.Received(1)
            .ObterPorIdAsync(_base.Inscricao.Id, Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    }
}
