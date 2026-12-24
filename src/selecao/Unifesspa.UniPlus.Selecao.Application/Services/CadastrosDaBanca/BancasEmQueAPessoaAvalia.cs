namespace Unifesspa.UniPlus.Selecao.Application.Services.CadastrosDaBanca;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;

/// <summary>
/// Diz, sem registrar acesso, em que bancas do processo a pessoa consegue ler os cadastros: as que passam pela permissão que as rotas de
/// leitura exigem e em que <see cref="QuemLeOsCadastros"/> a identifica.
/// </summary>
public sealed class BancasEmQueAPessoaAvalia(ResolvedorDoAtoDaBancaDaEtapa resolvedor, QuemLeOsCadastros quemLe, IVerificadorDeAcesso verificador)
{
    /// <summary>
    /// As bancas, ou a lista vazia quando não há nenhuma. A identidade incompleta e o processo que não existe recusam a consulta.
    /// </summary>
    internal async Task<Result<IReadOnlyList<BancaDeAvaliacaoDto>>> ConsultarAsync(Guid processoId, CancellationToken cancellationToken)
    {
        Result<IReadOnlyList<ContextoDaBanca>> contextos = await resolvedor.ContextosDaLeituraAsync(processoId, cancellationToken).ConfigureAwait(false);
        if (contextos.IsFailure) return Result<IReadOnlyList<BancaDeAvaliacaoDto>>.Failure(contextos.Error!);
        List<BancaDeAvaliacaoDto> bancas = [];
        foreach (ContextoDaBanca contexto in contextos.Value!)
        {
            ResultadoDoAcesso acesso = await CapacidadesNosAtosDoInep.PodeNoContextoAsync(
                verificador, processoId, contexto.Ato, PermissaoSelecao.AvaliacoesAvaliar, cancellationToken).ConfigureAwait(false);
            if (acesso is ResultadoDoAcesso.IdentidadeIncompleta) return Result<IReadOnlyList<BancaDeAvaliacaoDto>>.Failure(AcessoAoProcesso.Recusa(acesso));
            if (acesso is not ResultadoDoAcesso.Permitido) continue;
            Result<LeitorDosCadastros> leitor = await quemLe.IdentificarAsync(contexto.Ato, processoId, cancellationToken).ConfigureAwait(false);
            if (leitor.IsSuccess) bancas.Add(Projetar(contexto, leitor.Value!));
        }

        return Result<IReadOnlyList<BancaDeAvaliacaoDto>>.Success(bancas);
    }

    private static BancaDeAvaliacaoDto Projetar(ContextoDaBanca contexto, LeitorDosCadastros leitor) => new(
        contexto.Ato.Fase.FaseId, contexto.Ato.Vinculos.EtapaId!.Value, leitor.BancaId, contexto.Banca.Citacao, leitor.Conduz,
        contexto.Banca.Tipo.Papel.Codigo(), contexto.Banca.Regra!.Modo.Codigo());
}
