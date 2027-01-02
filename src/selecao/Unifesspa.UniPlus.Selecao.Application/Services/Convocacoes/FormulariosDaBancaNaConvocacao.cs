namespace Unifesspa.UniPlus.Selecao.Application.Services.Convocacoes;

using Unifesspa.UniPlus.Ingresso.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

/// <summary>Os formulários que a banca de pré-análise confere numa convocação, cada um com o prazo de envio.</summary>
public sealed class FormulariosDaBancaNaConvocacao(
    IConvocacaoReader convocacoes, IProcessoSeletivoRepository processos, IRegistroCodecsEnvelope registroCodecs)
{
    /// <summary>Vazio quando o Ingresso não devolve a convocação, por estar excluída ou por a chamada não ter sido publicada.</summary>
    /// <exception cref="InvalidOperationException">Uma versão da configuração do processo não pôde ser lida.</exception>
    internal async Task<IReadOnlyList<FormularioDaChamada>> ListarAsync(Guid processoId, BancaDaEtapa banca, Guid inscricaoId,
        Guid convocacaoId, CancellationToken cancellationToken) =>
        await LerAsync(processoId, inscricaoId, convocacaoId, cancellationToken).ConfigureAwait(false) is { } convocacao
            ? DaProdutora(convocacao, banca)
            : [];

    /// <summary>A convocação com todos os formulários dela; nula quando o Ingresso não a devolve.</summary>
    /// <exception cref="InvalidOperationException">Uma versão da configuração do processo não pôde ser lida.</exception>
    internal async Task<ConvocacaoDaPessoa?> LerAsync(
        Guid processoId, Guid inscricaoId, Guid convocacaoId, CancellationToken cancellationToken)
    {
        IReadOnlyList<ConvocacaoView> daInscricao = await convocacoes.DaInscricaoAsync(inscricaoId, cancellationToken).ConfigureAwait(false);
        if (daInscricao.FirstOrDefault(convocacao => convocacao.Id == convocacaoId) is not { } convocacao)
        {
            return null;
        }

        VersoesDoProcessoLidas versoes = await VersoesDoProcessoLidas
            .DoProcessoAsync(processos, registroCodecs, processoId, cancellationToken).ConfigureAwait(false);
        return ComOsFormularios(convocacao, versoes);
    }

    /// <summary>
    /// As convocações dos cadastros que o Ingresso devolve, por convocação, cada uma com todos os formulários dela. As convocações e as versões
    /// da configuração são lidas uma só vez.
    /// </summary>
    /// <exception cref="InvalidOperationException">Uma versão da configuração do processo não pôde ser lida.</exception>
    internal async Task<IReadOnlyDictionary<Guid, ConvocacaoDaPessoa>> ListarDasConvocacoesAsync(
        Guid processoId, IReadOnlyCollection<CadastroNaBanca> cadastros, CancellationToken cancellationToken)
    {
        IReadOnlyList<ConvocacaoView> dasInscricoes = await convocacoes.DasInscricoesAsync(
            [.. cadastros.Select(static cadastro => cadastro.InscricaoId).Distinct()], cancellationToken).ConfigureAwait(false);
        HashSet<Guid> pedidas = [.. cadastros.Select(static cadastro => cadastro.ConvocacaoId)];
        VersoesDoProcessoLidas versoes = await VersoesDoProcessoLidas
            .DoProcessoAsync(processos, registroCodecs, processoId, cancellationToken).ConfigureAwait(false);
        return dasInscricoes.Where(convocacao => pedidas.Contains(convocacao.Id))
            .ToDictionary(static convocacao => convocacao.Id, convocacao => ComOsFormularios(convocacao, versoes));
    }

    private static ConvocacaoDaPessoa ComOsFormularios(ConvocacaoView convocacao, VersoesDoProcessoLidas versoes)
    {
        Result<ConvocacaoDaPessoa> lida = FormulariosDaConvocacao.De(convocacao, versoes);
        return lida.IsSuccess
            ? lida.Value!
            : throw new InvalidOperationException($"O prazo dos formulários da convocação não pôde ser lido ({lida.Error!.Code}).");
    }

    /// <summary>Se o prazo de cada um já terminou. Falso sem formulário nenhum: não há prazo que tenha terminado.</summary>
    internal static bool PrazoEncerradoEmTodos(IReadOnlyList<FormularioDaChamada> formularios, DateTimeOffset instante) =>
        formularios.Count > 0 && formularios.All(formulario => formulario.Prazo.PosicaoDe(instante) == PosicaoNaJanela.Depois);

    /// <summary>Os formulários da convocação que alimentam a etapa da banca.</summary>
    internal static FormularioDaChamada[] DaProdutora(ConvocacaoDaPessoa convocacao, BancaDaEtapa banca) => DaProdutora(
        new FormulariosDaChamada(PedidoDaChamada.De(convocacao.Convocacao), convocacao.Versao, convocacao.Formularios), banca);

    /// <summary>Os formulários da chamada que alimentam a etapa da banca.</summary>
    internal static FormularioDaChamada[] DaProdutora(FormulariosDaChamada daChamada, BancaDaEtapa banca)
    {
        EtapaProcesso etapa = daChamada.Versao.Lida.Configuracao.Avaliacao.Etapas.Single(etapa => etapa.Bancas.Any(daEtapa => daEtapa.Id == banca.Id));
        return [.. daChamada.Formularios.Where(formulario =>
            etapa.Vinculos.LigamAoFormulario(daChamada.Chamada.FaseChave, formulario.Formulario.EtapaProdutoraChave))];
    }
}
