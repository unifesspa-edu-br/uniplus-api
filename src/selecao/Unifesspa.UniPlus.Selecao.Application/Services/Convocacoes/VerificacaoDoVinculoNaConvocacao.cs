namespace Unifesspa.UniPlus.Selecao.Application.Services.Convocacoes;

using Domain.Interfaces;
using Domain.ProcessosSeletivos.Formularios;
using Domain.ValueObjects;

using DTOs;

using Inscricoes;

using Kernel.Domain.ValueObjects;
using Kernel.Results;

using Unifesspa.UniPlus.Regras.Formularios;

/// <summary>
/// A verificação do vínculo que a pessoa convocada pede. Só se consulta quando algum documento da convocação depende do
/// vínculo, ainda não há resposta guardada e o prazo de envio de algum desses formulários está aberto. A resposta guardada
/// vale mesmo depois do prazo.
/// </summary>
public sealed class VerificacaoDoVinculoNaConvocacao(
    IConsultasDeVinculoRepository guardadas, ConsultaDoVinculoPorChamada consulta, RelogioDoEnvio relogio)
{
    public async Task<Result<ConsultaDeVinculoDto>> VerificarAsync(ConvocacaoDeQuemChama pedido, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(pedido);

        IReadOnlyList<FormularioDaChamada> dependentes = pedido.Convocacao.Versao
            .QueDependemDoVinculo(pedido.Convocacao.Formularios);
        if (dependentes.Count == 0)
        {
            return Resposta(VinculoNaConvocacao.SemAplicacao, prazoAberto: false);
        }

        IReadOnlyDictionary<Guid, VinculoVerificado> guardado = await guardadas
            .ObterAsync(pedido.Convocacao.Chamada, [pedido.Inscricao.Id], cancellationToken).ConfigureAwait(false);
        return guardado.TryGetValue(pedido.Inscricao.Id, out VinculoVerificado? verificado)
            ? Resposta(new VinculoNaConvocacao(SeAplica: true, verificado), prazoAberto: false)
            : await ConsultarNoPrazoAsync(pedido, dependentes, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result<ConsultaDeVinculoDto>> ConsultarNoPrazoAsync(
        ConvocacaoDeQuemChama pedido, IReadOnlyList<FormularioDaChamada> dependentes, CancellationToken cancellationToken)
    {
        if (RecusaDoPrazo(dependentes) is { } recusa)
        {
            return Result<ConsultaDeVinculoDto>.Failure(recusa);
        }

        IReadOnlyDictionary<Guid, VinculoVerificado> obtido = await consulta.VerificarAsync(pedido.Convocacao.Chamada,
            new Dictionary<Guid, Cpf> { [pedido.Inscricao.Id] = pedido.Inscricao.Titular.Cpf }, cancellationToken).ConfigureAwait(false);
        // O prazo pode ter terminado durante a espera; aí a pessoa já não pode verificar de novo.
        return Resposta(new VinculoNaConvocacao(SeAplica: true, obtido.GetValueOrDefault(pedido.Inscricao.Id)),
            prazoAberto: RecusaDoPrazo(dependentes) is null);
    }

    // Basta um formulário com o prazo aberto; sem nenhum, a recusa é a do primeiro deles.
    private DomainError? RecusaDoPrazo(IReadOnlyList<FormularioDaChamada> dependentes)
    {
        Result<EnvioDasRespostas> agora = relogio.Agora();
        if (agora.IsFailure)
        {
            return agora.Error;
        }

        DomainError?[] recusas = [.. dependentes.Select(f =>
            PrazosDeEnvioDosFormularios.RecusaDoEnvio(f.Prazo, agora.Value!.Instante, agora.Value.Fuso))];
        return Array.Exists(recusas, static r => r is null) ? null : recusas[0];
    }

    private static Result<ConsultaDeVinculoDto> Resposta(VinculoNaConvocacao vinculo, bool prazoAberto) =>
        Result<ConsultaDeVinculoDto>.Success(vinculo.ParaResposta(prazoAberto));
}
