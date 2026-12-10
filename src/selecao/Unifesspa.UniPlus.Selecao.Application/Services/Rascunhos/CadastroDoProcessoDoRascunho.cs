namespace Unifesspa.UniPlus.Selecao.Application.Services.Rascunhos;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ConferenciaDaConfiguracao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Confere e registra o processo nascido do documento do rascunho.</summary>
public sealed class CadastroDoProcessoDoRascunho(
    ConfiguracaoDoRascunhoAPublicar configuracao, IProcessoSeletivoRepository processos,
    RegistroDoProcessoDoRascunho registro, IUnitOfWork unitOfWork)
{
    internal async Task<Result> CadastrarAsync(RascunhoDeProcessoSeletivo rascunho, InstanteDoComando instante, CancellationToken cancellationToken)
    {
        Result<ConfiguracaoDoRascunho> montada = await configuracao.MontarAsync(rascunho, instante, cancellationToken).ConfigureAwait(false);
        return montada.IsFailure ? Result.ValidationFailure(montada.Errors)
            : await ConferirERegistrarAsync(montada.Value!, rascunho, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result> ConferirERegistrarAsync(ConfiguracaoDoRascunho montada, RascunhoDeProcessoSeletivo rascunho, CancellationToken cancellationToken)
    {
        ConfiguracaoDeclarada declaracao = montada.Origem.DeclaracaoConferida(montada.Processo);
        List<FieldError> causas = [.. ConferenciaDoCadastroDoProcesso.Conferir(declaracao, montada.Lida.DadosParaOpcoes,
            new MotivosEscolhidos(montada.Lida.MotivosEscolhidos, VersaoConfiguracao.NumeroDaAbertura))];
        causas.AddRange(await RecusaDoUsoAsync(declaracao, causas, cancellationToken).ConfigureAwait(false));
        IReadOnlyList<FieldError> recusas = ConferenciaDaConfiguracaoAoCongelar.NoDocumento(causas, declaracao, montada.Origem);
        if (recusas.Count > 0) return Result.ValidationFailure(recusas);
        await registro.RegistrarAsync(montada, rascunho, cancellationToken).ConfigureAwait(false);
        return await GravarAsync(montada, declaracao, cancellationToken).ConfigureAwait(false);
    }

    private async Task<IReadOnlyList<FieldError>> RecusaDoUsoAsync(ConfiguracaoDeclarada declaracao, IReadOnlyList<FieldError> recusas, CancellationToken cancellationToken)
    {
        IdentificadorLegivel? identificador = declaracao.Identidade.IdentificadorLegivel;
        if (identificador is null || recusas.Any(static erro => erro.Field == IdentidadeDoProcessoDeclarada.CampoDoIdentificadorLegivel)) return [];
        bool emUso = await processos.IdentificadorLegivelEmUsoAsync(identificador.Value, excluirId: null, cancellationToken).ConfigureAwait(false);
        return emUso ? [new FieldError(IdentidadeDoProcessoDeclarada.CampoDoIdentificadorLegivel, IdentificadorLegivelDeclarado.EmUso())] : [];
    }

    private async Task<Result> GravarAsync(ConfiguracaoDoRascunho montada, ConfiguracaoDeclarada declaracao, CancellationToken cancellationToken)
    {
        try
        {
            await unitOfWork.SalvarAlteracoesAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (Exception erro) when (CriarProcessoSeletivoCommandHandler.EhConflitoDeIdentificadorLegivel(erro))
        {
            unitOfWork.DescartarAlteracoesNaoSalvas();
            return Result.ValidationFailure([new FieldError(PonteiroNoDocumento.Converter(IdentidadeDoProcessoDeclarada.CampoDoIdentificadorLegivel, montada.Origem.OrigemDasCausas(declaracao))!, IdentificadorLegivelDeclarado.EmUso())]);
        }
        return Result.Success();
    }
}
