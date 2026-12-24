namespace Unifesspa.UniPlus.Selecao.Application.Services.CadastroDasBancas;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;

/// <summary>
/// O começo de toda mudança do cadastro das bancas, e o único lugar que decide quem a faz: confere a permissão, na unidade que cuida das
/// bancas da etapa ou da fase, antes de ler; bloqueia o processo para leitura, para que nenhuma retificação mude as bancas no meio, e só
/// então acha a análise na versão vigente do edital.
/// </summary>
public sealed class AcessoAoCadastroDasBancas(
    IVerificadorDeAcesso verificador, IUnidadeDasBancasNaVersaoVigente unidades, IProcessoSeletivoRepository processos,
    AnalisesNaVersaoVigente analises)
{
    /// <summary>A análise que a primeira banca do edital identifica.</summary>
    /// <returns>Falha com o não encontrado da banca quando a pessoa não tem a permissão ou a banca não identifica uma análise do lugar.</returns>
    internal async Task<Result<AnaliseComBancas>> ExigirNaAnaliseAsync(LugarDaAnalise lugar, CancellationToken cancellationToken)
    {
        Result permitido = await ExigirAsync(lugar.ParaOAcesso(), cancellationToken).ConfigureAwait(false);
        return permitido.IsFailure
            ? Result<AnaliseComBancas>.Failure(permitido.Error!)
            : await analises.DaBancaAsync(lugar, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>A análise que a banca faz, seja a banca do edital ou cadastrada pela unidade.</summary>
    /// <returns>Falha com o não encontrado da banca quando a pessoa não tem a permissão ou a banca não está no lugar.</returns>
    internal async Task<Result<AnaliseComBancas>> ExigirNaBancaAsync(BancaNoLugar banca, CancellationToken cancellationToken)
    {
        Result permitido = await ExigirAsync(banca.ParaOAcesso(), cancellationToken).ConfigureAwait(false);
        return permitido.IsFailure
            ? Result<AnaliseComBancas>.Failure(permitido.Error!)
            : await analises.QueTemABancaAsync(banca, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result> ExigirAsync((Guid ProcessoId, Guid FaseId, Guid? EtapaId, Guid BancaId) banca, CancellationToken cancellationToken)
    {
        Result permitido = await AcessoAoProcesso.ExigirNaBancaAsync((verificador, unidades), banca, PermissaoSelecao.BancasDesignar,
            ComposicaoDaBancaErrors.ComposicaoNaoEncontrada(banca.BancaId), cancellationToken).ConfigureAwait(false);
        if (permitido.IsSuccess)
        {
            await processos.TravarParaLeituraAsync(banca.ProcessoId, cancellationToken).ConfigureAwait(false);
        }

        return permitido;
    }
}
