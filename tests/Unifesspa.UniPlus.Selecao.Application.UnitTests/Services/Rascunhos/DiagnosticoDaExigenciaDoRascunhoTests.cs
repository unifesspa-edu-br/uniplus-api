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

    private async Task<Result<RascunhoSalvoDto>> SalvarAsync(string documento)
    {
        _cenario.TiposFase.ListarVivasPorCodigosAsync(default!, default).ReturnsForAnyArgs(
            [new TipoFaseView(Guid.CreateVersion7(), "INSCRICAO", "Inscrição", null, false, false, null, true, false, false, "NO_EDITAL")]);

        return await CriarRascunhoDeProcessoSeletivoCommandHandler.Handle(
            new CriarRascunhoDeProcessoSeletivoCommand(documento),
            _cenario.Preparacao,
            _cenario.UnidadesDoDocumento,
            _cenario.Rascunhos,
            _cenario.UnitOfWork,
            _cenario.Diagnostico,
            CancellationToken.None);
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
