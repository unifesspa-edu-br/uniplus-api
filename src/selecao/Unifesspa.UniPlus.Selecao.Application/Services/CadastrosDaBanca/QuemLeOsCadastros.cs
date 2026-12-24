namespace Unifesspa.UniPlus.Selecao.Application.Services.CadastrosDaBanca;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

/// <summary>Quem consulta os cadastros da banca.</summary>
/// <param name="BancaId">A banca dos cadastros.</param>
/// <param name="DesignacaoId">A designação em exercício da pessoa.</param>
/// <param name="Conduz">Se ela conduz o trabalho da banca.</param>
/// <param name="Decisao">A permissão que lhe abre os cadastros: a de conduzir ou, para quem só avalia, a de avaliar.</param>
internal sealed record LeitorDosCadastros(Guid BancaId, Guid DesignacaoId, bool Conduz, DecisaoPermitida Decisao)
{
    internal CadastrosVisiveis Visiveis => new(BancaId);

    internal bool EstaCom(AvaliacaoDaConvocacao avaliacao) => avaliacao.DesignacaoId == DesignacaoId;

    /// <summary>O filtro restrito aos cadastros que estão com quem consulta.</summary>
    internal FiltroDeCadastros SoOsDele(FiltroDeCadastros filtro) => filtro with { DesignacaoId = DesignacaoId };

    /// <summary>Quem avalia só abre o cadastro que está com ele; os demais apenas vê na lista.</summary>
    internal bool PodeAbrir(AvaliacaoDaConvocacao avaliacao) => Conduz || EstaCom(avaliacao);
}

/// <summary>Diz por qual designação e com que permissão a pessoa consulta os cadastros da banca.</summary>
public sealed class QuemLeOsCadastros(IVerificadorDeAcesso verificador, IDesignacoesDeQuemAvaliaRepository designacoes, AutoriaDoAto autoria)
{
    /// <summary>
    /// Quem consulta ou, quando a designação ou a permissão terminou depois de a rota decidir o acesso, a mesma recusa do processo que
    /// não existe.
    /// </summary>
    internal async Task<Result<LeitorDosCadastros>> IdentificarAsync(AtoAutorizadoDaBanca ato, Guid processoId, CancellationToken cancellationToken)
    {
        DesignacaoNaBanca? designacao = await designacoes
            .ObterEmExercicioAsync(ato.Vinculos.BancaId, autoria.Autora(), autoria.Agora(), cancellationToken).ConfigureAwait(false);
        DecisaoPermitida? conducao = await ConducaoDaBanca.DecidirAsync(verificador, ato, processoId, cancellationToken).ConfigureAwait(false);
        DecisaoPermitida? decisao = conducao ?? await AvaliarAsync(ato, processoId, cancellationToken).ConfigureAwait(false);
        return designacao is null || decisao is null
            ? Result<LeitorDosCadastros>.Failure(AcessoAoProcesso.NaoEncontrado())
            : Result<LeitorDosCadastros>.Success(new(designacao.BancaId, designacao.Id, conducao is not null, decisao));
    }

    private async Task<DecisaoPermitida?> AvaliarAsync(AtoAutorizadoDaBanca ato, Guid processoId, CancellationToken cancellationToken)
    {
        PermissionRequirement avaliar = PermissaoSelecao.AvaliacoesAvaliar.Requisito;
        return await verificador.AvaliarAsync(avaliar, ato.Recurso(processoId, avaliar.Sensibilidade).Value!, cancellationToken)
            .ConfigureAwait(false) as DecisaoPermitida;
    }
}
