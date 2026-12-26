namespace Unifesspa.UniPlus.Selecao.Application.Services.Convocacoes;

using Abstractions;

using Commands.Convocacoes;

using Domain.Interfaces;
using Domain.ValueObjects;

using DTOs;

using Kernel.Domain.ValueObjects;
using Kernel.Results;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Ingresso.Contracts;
using Unifesspa.UniPlus.Selecao.Contracts;

/// <summary>Verifica o vínculo dos convocados ainda sem resposta.</summary>
public sealed class VerificacaoDoVinculoDosConvocados(IConvocacaoReader convocacoes, IConsultasDeVinculoRepository guardadas,
    IAcessoNaFaseDoProcesso acesso, ICpfsDasInscricoes cpfs, ConsultaDoVinculoPorChamada consulta)
{
    public async Task<Result<VerificacaoDosConvocadosDto>> VerificarAsync(VerificarVinculoDosConvocadosCommand pedido,
        ChamadaPublicadaView chamada, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(pedido);
        ArgumentNullException.ThrowIfNull(chamada);
        Guid[] inscricoes = [.. (await convocacoes.DaChamadaAsync(chamada.ChamadaId, cancellationToken).ConfigureAwait(false))
            .Select(static convocacao => convocacao.InscricaoId).Distinct()];
        ChamadaDaVerificacao identificacao = new(chamada.FaseChave, chamada.Numero);
        IReadOnlyDictionary<Guid, VinculoVerificado> respostas = await guardadas.ObterAsync(identificacao, inscricoes, cancellationToken).ConfigureAwait(false);
        Guid[] pendentes = [.. inscricoes.Where(id => !respostas.ContainsKey(id))];
        if (pendentes.Length == 0) return Result<VerificacaoDosConvocadosDto>.Success(new(0, 0));
        // O sorteio evita que um CPF que faça a consulta falhar impeça sempre as mesmas pessoas de avançar.
        Guid[] grupo = [.. pendentes.OrderBy(_ => Random.Shared.NextInt64()).Take(ConsultaDoVinculoPorChamada.MaximoPorGrupo)];
        return await ConsultarAsync(pedido, identificacao, grupo, pendentes.Length, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result<VerificacaoDosConvocadosDto>> ConsultarAsync(VerificarVinculoDosConvocadosCommand pedido,
        ChamadaDaVerificacao chamada, Guid[] grupo, int pendentes, CancellationToken cancellationToken)
    {
        AcessoNaFase decisao = await acesso.RegistrarInscricoesExibidasAsync(PermissaoDeConsultarConvocados.Requisito,
            pedido.ProcessoSeletivoId, pedido.FaseId, grupo, cancellationToken).ConfigureAwait(false);
        if (decisao.Resultado != ResultadoDoAcesso.Permitido) return Result<VerificacaoDosConvocadosDto>.Failure(decisao.Recusa!);
        IReadOnlyDictionary<Guid, Cpf> encontrados = await cpfs.LerAsync(pedido.ProcessoSeletivoId, grupo, cancellationToken).ConfigureAwait(false);
        if (grupo.Any(id => !encontrados.ContainsKey(id))) throw new InvalidOperationException("Não foi possível obter o CPF de uma inscrição.");
        IReadOnlyDictionary<Guid, VinculoVerificado> respostas = await consulta.VerificarComReducaoAsync(chamada,
            grupo.ToDictionary(id => id, id => encontrados[id]), cancellationToken).ConfigureAwait(false);
        int verificadas = grupo.Count(respostas.ContainsKey);
        return Result<VerificacaoDosConvocadosDto>.Success(new(verificadas, pendentes - verificadas));
    }
}
