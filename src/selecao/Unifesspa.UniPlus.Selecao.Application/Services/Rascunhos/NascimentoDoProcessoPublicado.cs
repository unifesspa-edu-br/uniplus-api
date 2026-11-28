namespace Unifesspa.UniPlus.Selecao.Application.Services.Rascunhos;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

/// <summary>
/// O que a publicação do rascunho acrescenta ao contexto do banco depois de conferido tudo: o processo que nasceu, os motivos que o
/// documento escolheu e a remoção do rascunho. Nada é salvo aqui: a gravação única da versão congelada leva tudo na mesma transação,
/// e a recusa dela descarta o que foi acrescentado.
/// </summary>
public sealed class NascimentoDoProcessoPublicado(
    IProcessoSeletivoRepository processos,
    IMotivoDeDecisaoDoProcessoRepository motivos,
    IRascunhoDeProcessoSeletivoRepository rascunhos)
{
    internal async Task RegistrarAsync(ConfiguracaoDoRascunho nascido, RascunhoDeProcessoSeletivo rascunho, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(nascido);
        ArgumentNullException.ThrowIfNull(rascunho);

        await processos.AdicionarAsync(nascido.Processo, cancellationToken).ConfigureAwait(false);
        foreach (MotivoEscolhidoComOrigem escolha in nascido.Lida.MotivosEscolhidos)
        {
            await motivos.AdicionarAsync(escolha.Escolhido.ParaOProcesso(nascido.Processo.Id), cancellationToken).ConfigureAwait(false);
        }

        rascunhos.Remover(rascunho);
    }
}
