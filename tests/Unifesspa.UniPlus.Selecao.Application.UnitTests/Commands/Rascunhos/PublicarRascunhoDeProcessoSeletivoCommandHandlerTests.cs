namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.Rascunhos;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.Commands.Rascunhos;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.Rascunhos;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ImportacaoDoResultado;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ProvaPresencial;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.DublesDoCongelamentoDeTeste;

/// <summary>
/// A ordem do tratador da publicação do rascunho: a trava da linha, a permissão de publicar sob a trava, a revisão, o instante lido
/// uma só vez depois da trava, a leitura do documento, o nascimento do processo em memória e a conferência única. A recusa não grava
/// nada, não acrescenta o processo ao contexto e deixa o rascunho intacto.
/// </summary>
public sealed class PublicarRascunhoDeProcessoSeletivoCommandHandlerTests
{
    private const string ConformidadeInsuficiente = "ProcessoSeletivo.ConformidadeInsuficiente";
    private const string PeriodoSemFaseDeColeta = "ProcessoSeletivo.PeriodoInscricaoObrigatorioSemFaseDeColeta";

    private static readonly DateTimeOffset Agora = new(2026, 11, 28, 12, 0, 0, TimeSpan.Zero);

    private readonly CenarioDoRascunho _cenario = new();
    private readonly TimeProvider _relogioDoInstante = Substitute.For<TimeProvider>();
    private readonly IMotivoDeDecisaoDoProcessoRepository _motivos = MotivoDeTeste.SemEscolha();
    private readonly ServicosDoCongelamentoDeTeste _servicos;

    public PublicarRascunhoDeProcessoSeletivoCommandHandlerTests()
    {
        _relogioDoInstante.GetUtcNow().Returns(Agora);
        _servicos = new ServicosDoCongelamentoDeTeste().ComRepositorio(_cenario.Processos).ComUnitOfWork(_cenario.UnitOfWork);
    }

    private Task<(Result Resposta, IEnumerable<object> Eventos)> Publicar(Guid id, PrecondicaoIfMatch precondicao)
    {
        _servicos.ComDocumentos(RepositorioDeDocumento(id));
        PublicarRascunhoDeProcessoSeletivoCommand comando = new(
            id, precondicao, new EditalDeclarado("001/2026", null, null, Guid.CreateVersion7(), null), PublicacaoDeTeste.NovoAto());

        return PublicarRascunhoDeProcessoSeletivoCommandHandler.Handle(
            comando,
            _cenario.Bloqueio,
            new LeituraDoInstanteDoComando(_relogioDoInstante, new ResolvedorFusoDeTeste()),
            new ConfiguracaoDoRascunhoAPublicar(_cenario.Leitura, _cenario.UnidadesDoDocumento),
            _servicos.Congelamento(),
            new RegistroDoProcessoDoRascunho(_cenario.Processos, _motivos, _cenario.Rascunhos),
            CancellationToken.None);
    }

    private async Task<Result> Recusar(RascunhoDeProcessoSeletivo rascunho)
    {
        (Result resposta, IEnumerable<object> eventos) = await Publicar(rascunho.Id, CenarioDoRascunho.Precondicao(rascunho));
        eventos.Should().BeEmpty();

        return resposta;
    }

    private async Task NadaFoiGravadoNemAcrescentado()
    {
        await _cenario.Processos.DidNotReceiveWithAnyArgs().AdicionarAsync(default!, default);
        await _motivos.DidNotReceiveWithAnyArgs().AdicionarAsync(default!, default);
        _cenario.Rascunhos.DidNotReceiveWithAnyArgs().Remover(default!);
        await _cenario.UnitOfWork.DidNotReceiveWithAnyArgs().SalvarAlteracoesAsync(default);
    }

    private async Task NemODocumentoNemOInstanteForamLidos()
    {
        _relogioDoInstante.DidNotReceive().GetUtcNow();
        await _cenario.Unidades.DidNotReceiveWithAnyArgs().ListarPorCodigosAsync(default!, default);
    }

    [Fact(DisplayName = "Sem If-Match a recusa é a 428, antes de bloquear a linha")]
    public async Task SemIfMatch_428AntesDaTrava()
    {
        (Result resposta, _) = await Publicar(Guid.CreateVersion7(), PrecondicaoIfMatch.Ausente);

        resposta.Error!.Code.Should().Be(PrecondicaoErrorCodes.Requerida);
        await _cenario.Rascunhos.DidNotReceiveWithAnyArgs().ObterParaMutacaoAsync(default, default);
        await NemODocumentoNemOInstanteForamLidos();
    }

    [Fact(DisplayName = "Sem a linha do rascunho e com o processo de mesmo identificador, a recusa é o 409 já publicado")]
    public async Task LinhaAusenteComProcesso_JaPublicado()
    {
        Guid id = Guid.CreateVersion7();
        _cenario.Processos.ObterEstadoAsync(id, Arg.Any<CancellationToken>()).Returns(new Unifesspa.UniPlus.Selecao.Domain.Interfaces.EstadoDoProcesso(Guid.Empty, Unifesspa.UniPlus.Selecao.Domain.Enums.SituacaoDoProcessoSeletivo.Publicado, true));

        (Result resposta, IEnumerable<object> eventos) = await Publicar(id, PrecondicaoIfMatch.DeTags(["\"1\""]));

        resposta.Error!.Code.Should().Be(RascunhoDeProcessoSeletivoErrorCodes.JaPublicado);
        eventos.Should().BeEmpty();
        await NemODocumentoNemOInstanteForamLidos();
        await NadaFoiGravadoNemAcrescentado();
    }

    [Fact(DisplayName = "Sem a linha e sem processo, a recusa é a do rascunho inexistente")]
    public async Task LinhaAusenteSemProcesso_NaoEncontrado()
    {
        (Result resposta, _) = await Publicar(Guid.CreateVersion7(), PrecondicaoIfMatch.DeTags(["\"1\""]));

        resposta.Error!.Code.Should().Be(ProcessoSeletivoErrorCodes.NaoEncontrado);
        await NemODocumentoNemOInstanteForamLidos();
    }

    [Fact(DisplayName = "Quem perde a permissão durante a espera pela trava recebe a recusa do rascunho inexistente, antes de qualquer leitura")]
    public async Task PermissaoPerdidaSobATrava_NaoEncontrado()
    {
        RascunhoDeProcessoSeletivo rascunho = _cenario.ExisteUmRascunhoNaRevisao1(CenarioDoRascunho.Ceps);
        _cenario.NaoPodeConfigurarEm(CenarioDoRascunho.Ceps);

        Result resposta = await Recusar(rascunho);

        resposta.Error!.Code.Should().Be(ProcessoSeletivoErrorCodes.NaoEncontrado);
        await NemODocumentoNemOInstanteForamLidos();
        await NadaFoiGravadoNemAcrescentado();
    }

    [Fact(DisplayName = "A revisão obsoleta é a 412, depois da permissão e antes de ler o instante e o documento")]
    public async Task RevisaoObsoleta_412AntesDeLer()
    {
        RascunhoDeProcessoSeletivo rascunho = _cenario.ExisteUmRascunhoNaRevisao1(CenarioDoRascunho.Ceps);

        (Result resposta, _) = await Publicar(rascunho.Id, PrecondicaoIfMatch.DeTags(["\"7\""]));

        resposta.Error!.Code.Should().Be(PrecondicaoErrorCodes.Falhou);
        await NemODocumentoNemOInstanteForamLidos();
        await NadaFoiGravadoNemAcrescentado();
    }

    [Fact(DisplayName = "O instante é lido uma só vez, depois da trava")]
    public async Task Instante_ELidoUmaSoVezDepoisDaTrava()
    {
        RascunhoDeProcessoSeletivo rascunho = _cenario.ExisteUmRascunhoNaRevisao1(CenarioDoRascunho.Ceps);

        await Recusar(rascunho);

        _relogioDoInstante.Received(1).GetUtcNow();
        Received.InOrder(() =>
        {
            _ = _cenario.Rascunhos.ObterParaMutacaoAsync(rascunho.Id, Arg.Any<CancellationToken>());
            _ = _relogioDoInstante.GetUtcNow();
        });
    }

    [Fact(DisplayName = "A recusa da conferência não acrescenta processo, motivo nem remoção do rascunho e descarta o rastreamento")]
    public async Task RecusaDaConferencia_NaoGravaNemAcrescentaNada()
    {
        RascunhoDeProcessoSeletivo rascunho = _cenario.ExisteUmRascunhoNaRevisao1(CenarioDoRascunho.Ceps);

        Result resposta = await Recusar(rascunho);

        resposta.IsFailure.Should().BeTrue();
        await NadaFoiGravadoNemAcrescentado();
        _cenario.UnitOfWork.Received(1).DescartarAlteracoesNaoSalvas();
    }

    [Fact(DisplayName = "As recusas da leitura, da unidade e da conferência voltam juntas, na ordem, apontando a posição enviada")]
    public async Task SequenciaCompletaDasRecusas()
    {
        string documento = DocumentoComIdentificacaoECronogramaInvalidos();
        RascunhoDeProcessoSeletivo rascunho = _cenario.ExisteUmRascunhoNaRevisao1(CenarioDoRascunho.Ceps, documento);

        Result resposta = await Recusar(rascunho);

        resposta.Errors.Select(static erro => (erro.Field, erro.Error.Code)).Should().Equal([.. CausasDaConfiguracao(), .. CausasDasReferencias()]);
    }

    private static (string?, string)[] CausasDaConfiguracao() =>
    [
            ("/identificacao/nome", ProcessoSeletivoErrorCodes.NomeAusente),
            ("/identificacao/origemCandidatos", ProcessoSeletivoErrorCodes.OrigemCandidatosAusente),
            ("/identificacao/identificadorLegivel", ProcessoSeletivoErrorCodes.IdentificadorLegivelAusente),
            ("/identificacao/localidadeCodigoIbge", ProcessoSeletivoErrorCodes.LocalidadeAusente),
            ("/atendimento", ConformidadeInsuficiente),
            ("/distribuicaoVagas", ConformidadeInsuficiente),
            ("/distribuicaoVagas", ConformidadeInsuficiente),
            ("/classificacao", ConformidadeInsuficiente),
            ("/taxaDeInscricao", ConformidadeInsuficiente),
            ("/fada", ConformidadeInsuficiente),
    ];

    private static (string?, string)[] CausasDasReferencias() =>
    [
            ("/identificacao/tipoProcessoCodigo", ProcessoSeletivoErrorCodes.TipoProcessoNaoEncontradoOuInativo),
            ("/cronograma/fases/0/tipoFaseCodigo", FaseCronogramaErrorCodes.TipoFaseNaoEncontrado),
            ("/identificacao/unidadeAdministradoraCodigo", ProcessoSeletivoErrorCodes.UnidadeAdministradoraNaoEncontrada),
            ("/provaPresencial", ProvaPresencialErrorCodes.PorDeclarar),
            ("/importacao", ImportacaoDoResultadoErrorCodes.PorDeclarar),
            ("periodoInscricaoInicio", PeriodoSemFaseDeColeta),
            ("periodoInscricaoFim", PeriodoSemFaseDeColeta),
    ];

    private static string DocumentoComIdentificacaoECronogramaInvalidos() => """
            {
              "identificacao": { "nome": "  ", "unidadeAdministradoraCodigo": "CGA", "tipoProcessoCodigo": "INEXISTENTE" },
              "cronograma": { "fases": [ { "chave": "sem_tipo", "tipoFaseCodigo": "TIPO_INEXISTENTE", "unidadeResponsavelCodigo": "CEPS" } ] }
            }
            """;
}
