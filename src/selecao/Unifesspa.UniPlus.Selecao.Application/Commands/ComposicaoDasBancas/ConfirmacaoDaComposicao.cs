namespace Unifesspa.UniPlus.Selecao.Application.Commands.ComposicaoDasBancas;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Application.Services.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

using BancaResolvida = Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas.AtuacaoEmBancaParalela.BancaResolvida;

/// <summary>
/// Confirma a composição da banca: confere as linhas em montagem e o que já está registrado contra o que a configuração
/// publicada declara e, sem nenhuma recusa, designa todas pela mesma portaria, no mesmo instante e pela mesma versão.
/// </summary>
public sealed class ConfirmacaoDaComposicaoHandler(ComposicaoDaBancaSobTrava sobTrava,
    LeituraDaDesignacao leitura, IPortariaDeDesignacaoRepository portarias, AutoriaDoAto autoria, IUnitOfWork unidade)
{
    private sealed record Preparada(Guid VersaoConfiguracaoId, DateTimeOffset Instante);

    public async Task<(Result Resposta, IEnumerable<object> Mensagens)> Handle(ConfirmarComposicaoDaBancaCommand comando, CancellationToken cancellationToken)
    {
        Result resultado = await ConfirmarPedidoAsync(comando, cancellationToken).ConfigureAwait(false);
        return (resultado, resultado.IsFailure ? [] : [new RefazerConvitesDasBancas(comando.ProcessoId, [comando.BancaId])]);
    }

    private async Task<Result> ConfirmarPedidoAsync(ConfirmarComposicaoDaBancaCommand comando, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(comando);
        Result<ComposicaoDaBanca> aberta = await sobTrava.AbrirDesignacoesComAsParalelasAsync(
            new(comando.ProcessoId, comando.FaseId, comando.EtapaId, comando.BancaId),
            ComposicaoDaBancaErrors.ComposicaoNaoEncontrada(comando.BancaId), cancellationToken).ConfigureAwait(false);
        return aberta.IsFailure ? Result.Failure(aberta.Error!) :
            await ConfirmarAsync(comando, aberta.Value!, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result> ConfirmarAsync(ConfirmarComposicaoDaBancaCommand comando, ComposicaoDaBanca composicao,
        CancellationToken cancellationToken)
    {
        // Todas as portarias das linhas antes da primeira designação, para duas transações não se esperarem em ordem cruzada.
        await portarias.TravarParaConfirmarAsync(comando.ProcessoId,
            [.. composicao.EmMontagem.Select(static linha => linha.PortariaId).OfType<Guid>().Distinct()], cancellationToken).ConfigureAwait(false);
        DateTimeOffset instante = autoria.Agora();
        Result<BancasPublicadas?> publicadas = await leitura.BancasPublicadasAsync(comando.ProcessoId, cancellationToken).ConfigureAwait(false);
        if (publicadas.IsFailure) { return Result.Failure(publicadas.Error!); }
        BancaResolvida? banca = publicadas.Value?.Bancas.ComComposicaoDeclarada(comando.BancaId);
        FatosDaConfirmacao fatos = await FatosAsync(comando, composicao, publicadas.Value, banca, cancellationToken).ConfigureAwait(false);
        List<FieldError> erros = [.. ErrosDoEstado(banca), .. composicao.ConferirConfirmacao(fatos, instante)];
        return erros.Count > 0 ? Result.ValidationFailure(erros) :
            await GravarAsync(composicao, new(publicadas.Value!.VersaoConfiguracaoId, instante), cancellationToken).ConfigureAwait(false);
    }

    private static IEnumerable<FieldError> ErrosDoEstado(BancaResolvida? banca)
    {
        if (banca is null) { yield return new(null, ComposicaoDaBancaErrors.ConfiguracaoNaoPublicada()); }
    }

    private async Task<FatosDaConfirmacao> FatosAsync(ConfirmarComposicaoDaBancaCommand comando, ComposicaoDaBanca composicao,
        BancasPublicadas? publicadas, BancaResolvida? banca, CancellationToken cancellationToken)
    {
        IReadOnlyList<DesignacaoNaBanca> montagem = composicao.EmMontagem;
        HashSet<Guid> impedidas = await leitura.ImpedidasPorInscricaoAsync(comando.ProcessoId, montagem, cancellationToken).ConfigureAwait(false);
        AtuacaoEmBancaParalela.ContextoDosTitulares? titulares = banca is null ? null : await leitura.TitularesEmOutrasBancasAsync(
            comando.ProcessoId, publicadas!, banca, [.. montagem.Where(l => l.Titularidade == TitularidadeNaBanca.Titular).Select(l => l.Pessoa)],
            cancellationToken).ConfigureAwait(false);
        return new(banca?.Composicao, impedidas, titulares);
    }

    private async Task<Result> GravarAsync(ComposicaoDaBanca composicao, Preparada preparada, CancellationToken cancellationToken)
    {
        composicao.Confirmar(preparada.VersaoConfiguracaoId, autoria.Autora(), preparada.Instante);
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
