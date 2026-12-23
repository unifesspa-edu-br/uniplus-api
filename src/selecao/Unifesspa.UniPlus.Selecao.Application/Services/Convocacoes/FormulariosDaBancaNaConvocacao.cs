namespace Unifesspa.UniPlus.Selecao.Application.Services.Convocacoes;

using Unifesspa.UniPlus.Ingresso.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

/// <summary>Os formulários que a banca de pré-análise confere numa convocação, cada um com o prazo de envio.</summary>
public sealed class FormulariosDaBancaNaConvocacao(
    IConvocacaoReader convocacoes, IProcessoSeletivoRepository processos, IRegistroCodecsEnvelope registroCodecs)
{
    /// <summary>Vazio quando o Ingresso não devolve a convocação, por estar excluída ou por a chamada não ter sido publicada.</summary>
    /// <exception cref="InvalidOperationException">Uma versão da configuração do processo não pôde ser lida.</exception>
    internal async Task<IReadOnlyList<FormularioDaChamada>> ListarAsync(Guid processoId, BancaDaEtapa banca, Guid inscricaoId,
        Guid convocacaoId, CancellationToken cancellationToken)
    {
        IReadOnlyList<ConvocacaoView> daInscricao = await convocacoes.DaInscricaoAsync(inscricaoId, cancellationToken).ConfigureAwait(false);
        if (daInscricao.FirstOrDefault(convocacao => convocacao.Id == convocacaoId) is not { } convocacao)
        {
            return [];
        }

        VersoesDoProcessoLidas versoes = await VersoesDoProcessoLidas
            .DoProcessoAsync(processos, registroCodecs, processoId, cancellationToken).ConfigureAwait(false);
        Result<ConvocacaoDaPessoa> lida = FormulariosDaConvocacao.De(convocacao, versoes);
        return lida.IsSuccess
            ? DaProdutora(lida.Value!, banca)
            : throw new InvalidOperationException($"O prazo dos formulários da convocação não pôde ser lido ({lida.Error!.Code}).");
    }

    private static FormularioDaChamada[] DaProdutora(ConvocacaoDaPessoa convocacao, BancaDaEtapa banca)
    {
        EtapaProcesso etapa = convocacao.Versao.Lida.Configuracao.Avaliacao.Etapas.Single(etapa => etapa.Bancas.Any(daEtapa => daEtapa.Id == banca.Id));
        return [.. convocacao.Formularios.Where(formulario =>
            etapa.Vinculos.LigamAoFormulario(convocacao.Convocacao.FaseChave, formulario.Formulario.EtapaProdutoraChave))];
    }
}
