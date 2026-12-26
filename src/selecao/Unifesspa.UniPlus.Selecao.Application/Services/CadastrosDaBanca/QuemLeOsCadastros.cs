namespace Unifesspa.UniPlus.Selecao.Application.Services.CadastrosDaBanca;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

/// <summary>Quem consulta os cadastros da banca.</summary>
/// <param name="BancaId">A banca dos cadastros.</param>
/// <param name="DesignacaoId">A designação em exercício da pessoa.</param>
/// <param name="Conducao">A decisão sobre a permissão de conduzir o trabalho da banca.</param>
/// <param name="Decisao">A permissão que lhe abre os cadastros: a de conduzir ou, para quem só avalia, a de avaliar.</param>
internal sealed record LeitorDosCadastros(Guid BancaId, Guid DesignacaoId, DecisaoDeAcesso Conducao, DecisaoPermitida Decisao)
{
    /// <summary>Se a pessoa conduz o trabalho da banca: a presidência, a vice-presidência ou quem substitui uma delas.</summary>
    internal bool Conduz => Conducao is DecisaoPermitida;

    /// <summary>
    /// As versões da configuração, entre as que as chamadas da banca seguem, em que ela decide por votação. O leitor que sai direto de
    /// <see cref="QuemLeOsCadastros"/> vem com a lista vazia: a listagem, o resumo e a busca pedem o leitor a
    /// <see cref="AcessoAoCadastro.IdentificarLeitorAsync"/>, que a preenche.
    /// </summary>
    internal IReadOnlyCollection<Guid> VersoesComVotacao { get; init; } = [];

    internal CadastrosVisiveis Visiveis => new(BancaId) { VersoesComVotacao = VersoesComVotacao };

    internal bool EstaCom(AvaliacaoDaConvocacao avaliacao) => avaliacao.DesignacaoId == DesignacaoId;

    /// <summary>O filtro restrito aos cadastros que estão com quem consulta.</summary>
    internal FiltroDeCadastros SoOsDele(FiltroDeCadastros filtro) => filtro with { DesignacaoId = DesignacaoId };

    /// <summary>
    /// Quem avalia só abre o cadastro que está com ele; os demais apenas vê na lista. O que a banca decide por votação abre para todos os
    /// que a compõem.
    /// </summary>
    internal bool PodeAbrir(CadastroRecebido cadastro) => Conduz || EstaCom(cadastro.Avaliacao) || DecidePorVotacao(cadastro.Encaminhamento);

    /// <summary>Em que ponto o cadastro está, pelo modo de decidir da banca na versão que a chamada segue.</summary>
    internal SituacaoDoCadastroNaBanca SituacaoDe(CadastroRecebido cadastro) =>
        DecidePorVotacao(cadastro.Encaminhamento) ? cadastro.Avaliacao.SituacaoNaVotacao : cadastro.Avaliacao.Situacao;

    /// <summary>Se a banca decide por votação o cadastro da chamada que a trouxe.</summary>
    internal bool DecidePorVotacao(EncaminhamentoDaConvocacao encaminhamento) => VersoesComVotacao.Contains(encaminhamento.VersaoConfiguracaoId);
}

/// <summary>Diz por qual designação e com que permissão a pessoa consulta os cadastros da banca.</summary>
public sealed class QuemLeOsCadastros(IVerificadorDeAcesso verificador, IDesignacoesDeQuemAvaliaRepository designacoes, AutoriaDoAto autoria)
{
    /// <summary>
    /// Quem consulta ou, quando a designação ou a permissão terminou depois de a rota decidir o acesso, a mesma recusa do processo que
    /// não existe. A falta das duas permissões fica registrada.
    /// </summary>
    internal async Task<Result<LeitorDosCadastros>> IdentificarAsync(AtoAutorizadoDaBanca ato, Guid processoId, CancellationToken cancellationToken)
    {
        DecisaoDeAcesso[] decisoes = await DecidirAsync(ato, processoId, cancellationToken).ConfigureAwait(false);
        if (decisoes.Length > 0 && !decisoes.OfType<DecisaoPermitida>().Any())
        {
            await verificador.RegistrarDesfechoAsync(decisoes, IntencaoDoRegistro.Pedido, cancellationToken).ConfigureAwait(false);
        }

        return await ComDesignacaoAsync(ato, decisoes, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>A mesma identificação, para quem só pergunta em que bancas a pessoa lê os cadastros.</summary>
    internal async Task<Result<LeitorDosCadastros>> IdentificarSemRegistrarAsync(
        AtoAutorizadoDaBanca ato, Guid processoId, CancellationToken cancellationToken) =>
        await ComDesignacaoAsync(ato, await DecidirAsync(ato, processoId, cancellationToken).ConfigureAwait(false), cancellationToken)
            .ConfigureAwait(false);

    /// <summary>Quem conduz a banca; para quem não conduz, a recusa fica registrada.</summary>
    internal async Task<Result<LeitorDosCadastros>> IdentificarQuemConduzAsync(
        AtoAutorizadoDaBanca ato, Guid processoId, CancellationToken cancellationToken)
    {
        Result<LeitorDosCadastros> leitor = await IdentificarAsync(ato, processoId, cancellationToken).ConfigureAwait(false);
        if (leitor.IsFailure || leitor.Value!.Conduz) return leitor;
        await verificador.RegistrarDesfechoAsync([leitor.Value!.Conducao], IntencaoDoRegistro.Pedido, cancellationToken)
            .ConfigureAwait(false);
        return Result<LeitorDosCadastros>.Failure(AtoAutorizadoDaBanca.DesignacaoMudou);
    }

    private async Task<Result<LeitorDosCadastros>> ComDesignacaoAsync(
        AtoAutorizadoDaBanca ato, DecisaoDeAcesso[] decisoes, CancellationToken cancellationToken)
    {
        DesignacaoNaBanca? designacao = await designacoes
            .ObterEmExercicioAsync(ato.Vinculos.BancaId, autoria.Autora(), autoria.Agora(), cancellationToken).ConfigureAwait(false);
        DecisaoPermitida? decisao = decisoes.OfType<DecisaoPermitida>().FirstOrDefault();
        return designacao is null || decisao is null
            ? Result<LeitorDosCadastros>.Failure(AcessoAoProcesso.NaoEncontrado())
            : Result<LeitorDosCadastros>.Success(new(designacao.BancaId, designacao.Id, decisoes[0], decisao));
    }

    // A primeira é sempre a de conduzir; a de avaliar só se decide para quem não conduz. Sem recurso da banca a conferir, não há
    // decisão nenhuma: nada se registra, e a resposta é a do cadastro que não existe.
    private async Task<DecisaoDeAcesso[]> DecidirAsync(AtoAutorizadoDaBanca ato, Guid processoId, CancellationToken cancellationToken)
    {
        DecisaoDeAcesso? conducao = await AvaliarAsync(ato, processoId, PermissaoSelecao.AvaliacoesConduzir.Requisito, cancellationToken)
            .ConfigureAwait(false);
        if (conducao is null) return [];
        if (conducao is DecisaoPermitida) return [conducao];
        DecisaoDeAcesso? avaliacao = await AvaliarAsync(ato, processoId, PermissaoSelecao.AvaliacoesAvaliar.Requisito, cancellationToken)
            .ConfigureAwait(false);
        return avaliacao is null ? [] : [conducao, avaliacao];
    }

    private Task<DecisaoDeAcesso?> AvaliarAsync(
        AtoAutorizadoDaBanca ato, Guid processoId, PermissionRequirement requisito, CancellationToken cancellationToken) =>
        PermissaoNaBanca.AvaliarAsync(verificador, ato, processoId, requisito, cancellationToken);
}
