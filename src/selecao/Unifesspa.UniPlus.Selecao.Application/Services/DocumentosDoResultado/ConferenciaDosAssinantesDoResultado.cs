namespace Unifesspa.UniPlus.Selecao.Application.Services.DocumentosDoResultado;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Assinantes;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Diz quem, da lista de assinantes da fase, pode assinar o documento do resultado agora. A lista é a da versão publicada; a situação de cada
/// pessoa e a relação entre as unidades são lidas do cadastro, sem cache.
/// </summary>
/// <remarks>
/// Não autoriza e não trava. A primeira leitura das pessoas num processo do servidor espera pelo servidor de identidade; as seguintes usam o
/// que já foi obtido dele. Por isso a leitura feita com as travas tomadas vem sempre depois de outra, feita sem elas.
/// </remarks>
public sealed class ConferenciaDosAssinantesDoResultado(LeituraDosAssinantesDaConfiguracao cadastro)
{
    /// <param name="fase">A fase do item do edital e a unidade responsável por ela, lidas na mesma versão.</param>
    /// <returns>Cada posição da lista, ou a recusa quando a fase não tem lista ou ninguém dela pode assinar.</returns>
    internal async Task<Result<AssinantesDaEmissao>> ConferirAsync(
        ConfiguracaoPublicada configuracao, UnidadeDaFase fase, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(configuracao);
        ArgumentNullException.ThrowIfNull(fase);
        FaseCronograma publicada = configuracao.Cronograma.CronogramaFases.Single(candidata => candidata.Id == fase.FaseId);
        if (publicada.Assinantes is not { } lista)
            return Result<AssinantesDaEmissao>.ValidationFailure([ConferenciaDosAssinantesNaEmissao.SemLista]);
        IReadOnlyDictionary<string, PessoaDoCadastroDeAssinantes> pessoas =
            await cadastro.LerPessoasAsync(lista.Codigos, cancellationToken).ConfigureAwait(false);
        EstruturaDasUnidadesAtivas estrutura = await cadastro.LerEstruturaAsync([fase.UnidadeId], cancellationToken).ConfigureAwait(false);
        return ConferenciaDosAssinantesNaEmissao.Conferir(lista, fase.UnidadeId, pessoas, estrutura);
    }
}
