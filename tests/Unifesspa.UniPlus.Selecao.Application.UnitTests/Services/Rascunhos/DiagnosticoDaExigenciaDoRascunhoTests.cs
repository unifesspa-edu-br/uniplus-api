namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.Rascunhos;

using AwesomeAssertions;

using Microsoft.Extensions.Time.Testing;

using NSubstitute;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.Rascunhos;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;

/// <summary>
/// O diagnóstico ao salvar traz, da mesma leitura que a publicação refaz, as causas das exigências: o modelo de documento citado que
/// não existe para o rascunho, que é de outro dono ou que não foi confirmado, e a falta de fase, de tipo de documento ou de formulário.
/// Cada causa aponta a posição que o documento enviou e não repete o identificador do modelo.
/// </summary>
public sealed class DiagnosticoDaExigenciaDoRascunhoTests
{
    private const string Fase = """ "faseChave": "inscricao" """;
    private readonly FakeTimeProvider _relogio = new();
    private readonly CenarioDoRascunho _cenario = new();

    private static string Ponteiro(int posicao, string campo) => $"/documentosExigidos/exigencias/{posicao}/{campo}";

    private static (string? Ponteiro, string Codigo)[] Pares(IEnumerable<FieldError> causas) =>
        [.. causas.Select(static causa => (causa.Field, causa.Error.Code))];

    private static string DocumentoCom(params string[] exigencias) => $$"""
        { "formato": "uniplus.selecao.configuracao", "versaoFormato": 1,
          "identificacao": { "nome": "Processo fictício", "unidadeAdministradoraCodigo": "CEPS" },
          "cronograma": { "fases": [ { "chave": "inscricao", "tipoFaseCodigo": "INSCRICAO" } ] },
          "documentosExigidos": { "exigencias": [ {{string.Join(", ", exigencias)}} ] },
          {{CenarioDoRascunho.SemProvaPresencial}} }
        """;

    private static string ComModelo(string chave, Guid modelo) => $$"""{ "chave": "{{chave}}", {{Fase}}, "modeloId": "{{modelo}}" }""";

    private ModeloDeDocumento Pendente(Guid dono) =>
        ModeloDeDocumento.IniciarPendente(dono, "Declaração", "ODT", _relogio, TimeSpan.FromMinutes(15)).Value!;

    private async Task<Result<RascunhoSalvoDto>> SalvarAsync(string documento)
    {
        _cenario.FasesCanonicas.ListarVivasPorCodigosAsync(default!, default).ReturnsForAnyArgs(
            [new FaseCanonicaView(Guid.CreateVersion7(), "INSCRICAO", "Inscrição", null, false, false, null, true, false, false, "NO_EDITAL")]);

        return await CriarRascunhoDeProcessoSeletivoCommandHandler.Handle(
            new CriarRascunhoDeProcessoSeletivoCommand(documento),
            _cenario.Preparacao,
            _cenario.UnidadesDoDocumento,
            _cenario.Rascunhos,
            _cenario.UnitOfWork,
            _cenario.Diagnostico,
            CancellationToken.None);
    }

    private static IEnumerable<FieldError> DoModelo(IEnumerable<FieldError> causas) =>
        causas.Where(static causa => causa.Field!.EndsWith("/modeloId", StringComparison.Ordinal));

    private static bool CitaOIdentificador(FieldError causa, params Guid[] identificadores) =>
        identificadores.Any(id => causa.Error.Message.Contains(id.ToString(), StringComparison.OrdinalIgnoreCase));

    [Fact(DisplayName = "O modelo inexistente e o modelo não confirmado salvam o rascunho e apontam a posição enviada, sem citar o identificador")]
    public async Task ModeloInexistenteENaoConfirmado_ApontamAPosicaoEnviadaSemIdentificador()
    {
        Guid ausente = Guid.CreateVersion7();
        ModeloDeDocumento pendente = Pendente(Guid.CreateVersion7());
        _cenario.Modelos.ListarDoProcessoAsync(Arg.Any<Guid>(), Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>()).Returns([pendente]);

        Result<RascunhoSalvoDto> salvo = await SalvarAsync(DocumentoCom(ComModelo("a", ausente), ComModelo("b", pendente.Id)));

        salvo.IsSuccess.Should().BeTrue();
        IEnumerable<FieldError> causas = DoModelo(salvo.Value!.Diagnosticos);
        Pares(causas).Should().Equal(
            (Ponteiro(0, "modeloId"), ModeloDaExigenciaErrorCodes.ModeloNaoEncontrado),
            (Ponteiro(1, "modeloId"), ModeloDeDocumentoErrorCodes.NaoConfirmado));
        causas.Should().NotContain(causa => CitaOIdentificador(causa, ausente, pendente.Id));
        await _cenario.UnitOfWork.Received(1).SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "O modelo confirmado de outro rascunho é recusado como inexistente: a consulta usa o identificador do rascunho salvo")]
    public async Task ModeloDeOutroDono_ETratadoComoInexistente()
    {
        Guid outroDono = Guid.CreateVersion7();
        ModeloDeDocumento deOutro = Confirmado(outroDono);
        RascunhoDeProcessoSeletivo rascunho = _cenario.ExisteUmRascunhoNaRevisao1(CenarioDoRascunho.Ceps, DocumentoCom(ComModelo("a", deOutro.Id)));
        SoOutroDonoTemOModelo(outroDono, deOutro);

        IReadOnlyList<FieldError> causas = await _cenario.DiagnosticarOSalvamentoAsync(rascunho);

        Pares(DoModelo(causas)).Should().Equal((Ponteiro(0, "modeloId"), ModeloDaExigenciaErrorCodes.ModeloNaoEncontrado));
        await _cenario.Modelos.DidNotReceive().ListarDoProcessoAsync(outroDono, Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>());
        await _cenario.Modelos.Received(1).ListarDoProcessoAsync(
            rascunho.Id, Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.Count == 1), Arg.Any<CancellationToken>());
    }

    private void SoOutroDonoTemOModelo(Guid outroDono, ModeloDeDocumento modelo)
    {
        _cenario.Modelos.ListarDoProcessoAsync(outroDono, Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>()).Returns([modelo]);
        _cenario.Modelos.ListarDoProcessoAsync(Arg.Is<Guid>(dono => dono != outroDono), Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>()).Returns([]);
    }

    private ModeloDeDocumento Confirmado(Guid dono)
    {
        ModeloDeDocumento modelo = Pendente(dono);
        modelo.Confirmar(2048, new string('a', 64), _relogio).IsSuccess.Should().BeTrue();
        return modelo;
    }

    [Fact(DisplayName = "A causa do modelo aponta a posição enviada, ainda que uma exigência anterior seja recusada e saia da lista lida")]
    public async Task ExigenciaAnteriorRecusada_CausaDoModeloApontaAPosicaoEnviada()
    {
        _cenario.Modelos.ListarDoProcessoAsync(Arg.Any<Guid>(), Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>()).Returns([]);

        IReadOnlyList<FieldError> causas = await _cenario.DiagnosticarOSalvamentoAsync(DocumentoCom(
            """{ "chave": "primeira" }""", """{ "chave": "segunda" }""", ComModelo("terceira", Guid.CreateVersion7())));

        Pares(causas).Should().Contain((Ponteiro(2, "modeloId"), ModeloDaExigenciaErrorCodes.ModeloNaoEncontrado));
        causas.Select(static causa => causa.Field).Should().NotContain(Ponteiro(0, "modeloId")).And.NotContain(Ponteiro(1, "modeloId"));
    }

    private Task<Result<RascunhoSalvoDto>> SalvarExigenciasSemFaseTipoEFormularioAsync() => SalvarAsync(DocumentoCom(
        """{ "chave": "sem_fase" }""",
        $$"""{ "chave": "sem_tipo", {{Fase}}, "formularioCodigo": "INSCRICAO" }""",
        $$"""{ "chave": "sem_formulario", {{Fase}}, "tipoDocumentoCodigo": "IDENTIDADE" }"""));

    [Fact(DisplayName = "A exigência sem fase, sem tipo de documento e sem formulário é salva, e cada falta é apontada no campo da exigência enviada")]
    public async Task ExigenciaSemFaseTipoEFormulario_ApontaCadaFalta()
    {
        Result<RascunhoSalvoDto> salvo = await SalvarExigenciasSemFaseTipoEFormularioAsync();

        salvo.IsSuccess.Should().BeTrue();
        Pares(salvo.Value!.Diagnosticos).Should().Contain(
        [
            (Ponteiro(0, "faseChave"), CodigosDeValidacao.Obrigatorio),
            (Ponteiro(0, "tipoDocumentoCodigo"), CodigosDeValidacao.Obrigatorio),
            (Ponteiro(0, "formularioCodigo"), CodigoDoFormularioErrorCodes.Obrigatorio),
            (Ponteiro(1, "tipoDocumentoCodigo"), CodigosDeValidacao.Obrigatorio),
            (Ponteiro(2, "formularioCodigo"), CodigoDoFormularioErrorCodes.Obrigatorio),
        ]);
        salvo.Value.Diagnosticos.Select(static causa => causa.Field).Should().NotContain(Ponteiro(1, "faseChave")).And.NotContain(Ponteiro(2, "faseChave"));
        await _cenario.UnitOfWork.Received(1).SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }
}
