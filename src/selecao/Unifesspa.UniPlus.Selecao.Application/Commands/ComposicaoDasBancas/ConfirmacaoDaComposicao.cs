namespace Unifesspa.UniPlus.Selecao.Application.Commands.ComposicaoDasBancas;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

using BancaResolvida = Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas.AtuacaoEmBancaParalela.BancaResolvida;

/// <summary>
/// Confirma a composição da banca: confere as linhas em montagem e o que já está registrado contra o que a configuração
/// publicada declara e, sem nenhuma recusa, designa todas pela mesma portaria, no mesmo instante e pela mesma versão.
/// </summary>
public sealed class ConfirmacaoDaComposicaoHandler(IVerificadorDeAcesso acesso, IUnidadeDasBancasNaVersaoVigente fases,
    IComposicaoDaBancaRepository repositorio, BloqueioDasBancasParalelas bloqueio, LeituraDaDesignacao leitura, AutoriaDoAto autoria,
    IUnitOfWork unidade)
{
    private sealed record Preparada(PortariaDeDesignacao Portaria, Guid VersaoConfiguracaoId, DateTimeOffset Instante);

    public async Task<Result> Handle(ConfirmarComposicaoDaBancaCommand comando, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(comando);
        Result resultadoDoAcesso = await AcessoAoProcesso.ExigirNaBancaAsync(
            (acesso, fases), (comando.ProcessoId, comando.FaseId, comando.EtapaId, comando.BancaId), PermissaoSelecao.BancasDesignar,
            ComposicaoDaBancaErrors.ComposicaoNaoEncontrada(comando.BancaId), cancellationToken).ConfigureAwait(false);
        if (resultadoDoAcesso.IsFailure) { return resultadoDoAcesso; }
        await bloqueio.BloquearAsync(comando.ProcessoId, comando.BancaId, cancellationToken).ConfigureAwait(false);
        ComposicaoDaBanca? composicao = await repositorio.ObterParaAlterarDesignacoesESubstituicoesAsync(comando.ProcessoId, comando.FaseId,
            comando.EtapaId, comando.BancaId, cancellationToken).ConfigureAwait(false);
        return composicao is null ? Result.Failure(ComposicaoDaBancaErrors.ComposicaoNaoEncontrada(comando.BancaId)) :
            await ConfirmarAposAcessoAsync(comando, composicao, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result> ConfirmarAposAcessoAsync(ConfirmarComposicaoDaBancaCommand comando, ComposicaoDaBanca composicao,
        CancellationToken cancellationToken)
    {
        DateTimeOffset instante = autoria.Agora();
        Result<BancasPublicadas?> publicadas = await leitura.BancasPublicadasAsync(comando.ProcessoId, cancellationToken).ConfigureAwait(false);
        if (publicadas.IsFailure) { return Result.Failure(publicadas.Error!); }
        BancaResolvida? banca = publicadas.Value?.Bancas.ComComposicaoDeclarada(comando.BancaId);
        Result<PortariaDeDesignacao> portaria = PortariaDeDesignacao.Criar(comando.ProcessoId, comando.NumeroDaPortaria);
        FatosDaConfirmacao fatos = await FatosAsync(comando, composicao, publicadas.Value, banca, cancellationToken).ConfigureAwait(false);
        List<FieldError> erros = [.. ErrosDoEstadoEDaPortaria(banca, portaria), .. composicao.ConferirConfirmacao(fatos, instante)];
        return erros.Count > 0 ? Result.ValidationFailure(erros) :
            await GravarAsync(composicao, new(portaria.Value!, publicadas.Value!.VersaoConfiguracaoId, instante), cancellationToken).ConfigureAwait(false);
    }

    private static IEnumerable<FieldError> ErrosDoEstadoEDaPortaria(BancaResolvida? banca, Result<PortariaDeDesignacao> portaria)
    {
        if (banca is null) { yield return new(null, ComposicaoDaBancaErrors.ConfiguracaoNaoPublicada()); }
        if (portaria.IsFailure) { yield return new("numeroDaPortaria", portaria.Error!); }
    }

    private async Task<FatosDaConfirmacao> FatosAsync(ConfirmarComposicaoDaBancaCommand comando, ComposicaoDaBanca composicao,
        BancasPublicadas? publicadas, BancaResolvida? banca, CancellationToken cancellationToken)
    {
        IReadOnlyList<DesignacaoNaBanca> montagem = composicao.EmMontagem;
        HashSet<Guid> impedidas = await leitura.ImpedidasPorInscricaoAsync(comando.ProcessoId, montagem, cancellationToken).ConfigureAwait(false);
        AtuacaoEmBancaParalela.ContextoDosTitulares? titulares = banca is null ? null : await leitura.TitularesEmOutrasBancasAsync(
            comando.ProcessoId, publicadas!, banca, [.. montagem.Where(l => l.Titularidade == TitularidadeNaBanca.Titular)],
            cancellationToken).ConfigureAwait(false);
        return new(banca?.Composicao, impedidas, titulares);
    }

    private async Task<Result> GravarAsync(ComposicaoDaBanca composicao, Preparada preparada, CancellationToken cancellationToken)
    {
        Guid portariaId = await repositorio.GarantirPortariaAsync(preparada.Portaria, preparada.Instante, cancellationToken).ConfigureAwait(false);
        composicao.Confirmar(portariaId, preparada.VersaoConfiguracaoId, autoria.Autora(), preparada.Instante);
        return await SalvarAsync(cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result> SalvarAsync(CancellationToken cancellationToken)
    {
        try { return await GravacaoDaComposicao.GravarAsync(unidade, cancellationToken).ConfigureAwait(false); }
        catch (Exception excecao) when (RecusaDaGravacaoDasDesignacoes.Erro(excecao) is { } erro)
        {
            unidade.DescartarAlteracoesNaoSalvas();
            return Result.Failure(erro);
        }
    }
}
