namespace Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;

/// <summary>
/// Responde, sem registrar acesso, o que a pessoa pode fazer nos atos do INEP pelas bancas do processo: para cada ato, se há ao
/// menos um contexto em que a permissão dele é concedida, no mesmo recurso da banca que o ato usa e com a classe de proteção que
/// a própria permissão declara. É pergunta de capacidade e não vale como decisão: quem entrega dado decide pelo ato.
/// </summary>
internal static class CapacidadesNosAtosDoInep
{
    private static readonly PermissaoSelecao[] PermissoesDosAtos =
    [
        PermissaoSelecao.EnviosInepGerar,
        PermissaoSelecao.NotasEnemImportar,
        PermissaoSelecao.LotesDoRetornoDoInepConsultar,
        PermissaoSelecao.EnviosDoInepConsultar,
    ];

    /// <summary>
    /// As capacidades da pessoa nos contextos do processo. A identidade incompleta recusa a consulta inteira, como em qualquer
    /// decisão de acesso; a ausência de concessão, de designação ou de contexto não é erro e deixa a capacidade falsa.
    /// </summary>
    internal static async Task<Result<CapacidadesNaBancaDto>> ConsultarAsync(
        IVerificadorDeAcesso verificador, Guid processoId, IReadOnlyList<AtoAutorizadoDaBanca> contextos, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(verificador);
        ArgumentNullException.ThrowIfNull(contextos);

        Dictionary<PermissaoSelecao, ResultadoDoAcesso> desfechos =
            await DesfechosDosAtosAsync(verificador, processoId, contextos, cancellationToken).ConfigureAwait(false);

        return desfechos.ContainsValue(ResultadoDoAcesso.IdentidadeIncompleta)
            ? Result<CapacidadesNaBancaDto>.Failure(AcessoAoProcesso.Recusa(ResultadoDoAcesso.IdentidadeIncompleta))
            : Result<CapacidadesNaBancaDto>.Success(Montar(desfechos));
    }

    private static async Task<Dictionary<PermissaoSelecao, ResultadoDoAcesso>> DesfechosDosAtosAsync(
        IVerificadorDeAcesso verificador, Guid processoId, IReadOnlyList<AtoAutorizadoDaBanca> contextos, CancellationToken cancellationToken)
    {
        Dictionary<PermissaoSelecao, ResultadoDoAcesso> desfechos = [];
        foreach (PermissaoSelecao permissao in PermissoesDosAtos)
        {
            desfechos[permissao] = await PodeEmAlgumContextoAsync(verificador, processoId, contextos, permissao, cancellationToken)
                .ConfigureAwait(false);
        }

        return desfechos;
    }

    private static CapacidadesNaBancaDto Montar(Dictionary<PermissaoSelecao, ResultadoDoAcesso> desfechos) => new(
        GerarEnvioAoInep: Permitida(desfechos, PermissaoSelecao.EnviosInepGerar),
        ImportarRetornoDoInep: Permitida(desfechos, PermissaoSelecao.NotasEnemImportar),
        ConsultarRetornoDoInep: Permitida(desfechos, PermissaoSelecao.LotesDoRetornoDoInepConsultar),
        ConsultarEnviosDoInep: Permitida(desfechos, PermissaoSelecao.EnviosDoInepConsultar),
        DecidirHomologacao: false);

    private static bool Permitida(Dictionary<PermissaoSelecao, ResultadoDoAcesso> desfechos, PermissaoSelecao permissao) =>
        desfechos[permissao] == ResultadoDoAcesso.Permitido;

    private static async Task<ResultadoDoAcesso> PodeEmAlgumContextoAsync(
        IVerificadorDeAcesso verificador, Guid processoId, IReadOnlyList<AtoAutorizadoDaBanca> contextos,
        PermissaoSelecao permissao, CancellationToken cancellationToken)
    {
        foreach (AtoAutorizadoDaBanca contexto in contextos)
        {
            Result<ResourceContext> recurso = contexto.Recurso(processoId, permissao.Requisito.Sensibilidade);
            ResultadoDoAcesso desfecho = recurso.IsSuccess
                ? await verificador.PodeAsync(permissao.Requisito, recurso.Value!, cancellationToken).ConfigureAwait(false)
                : ResultadoDoAcesso.Negado;
            if (desfecho is ResultadoDoAcesso.Permitido or ResultadoDoAcesso.IdentidadeIncompleta)
            {
                return desfecho;
            }
        }

        return ResultadoDoAcesso.Negado;
    }
}
