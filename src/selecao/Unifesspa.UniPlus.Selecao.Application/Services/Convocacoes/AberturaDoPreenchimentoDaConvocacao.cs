namespace Unifesspa.UniPlus.Selecao.Application.Services.Convocacoes;

using Domain.Entities;
using Domain.Interfaces;
using Domain.Services;
using Domain.ValueObjects;

using Inscricoes;

using Kernel.Results;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Regras.Formularios;

/// <summary>
/// Abre o preenchimento de um formulário de convocação para quem vai mudá-lo: com o que está guardado, a situação dos
/// formulários e os nomes do login, no instante da chamada. O instante se lê aqui, depois de o processo estar travado.
/// </summary>
public sealed class AberturaDoPreenchimentoDaConvocacao(IPreenchimentoDaConvocacaoRepository preenchimentos, RelogioDoEnvio relogio)
{
    public async Task<Result<PreenchimentoAbertoDaConvocacao>> AbrirAsync(
        FormularioDeUmaConvocacao pedido, IUserContext userContext, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(pedido);
        ArgumentNullException.ThrowIfNull(userContext);
        Result<EnvioDasRespostas> envio = relogio.Agora();
        Result<ContextoDaVersaoFixada> contexto = AvaliacaoDoFormularioDaConvocacao.Contexto(pedido);
        return envio.IsFailure || contexto.IsFailure
            ? Result<PreenchimentoAbertoDaConvocacao>.ValidationFailure([.. envio.Errors, .. contexto.Errors])
            : Result<PreenchimentoAbertoDaConvocacao>.Success(
                await LerAsync(pedido, ComOsNomesDoLogin(contexto.Value!, userContext), envio.Value!, cancellationToken).ConfigureAwait(false));
    }

    private static ContextoDaVersaoFixada ComOsNomesDoLogin(ContextoDaVersaoFixada contexto, IUserContext userContext) => contexto with
    {
        Admitidas = contexto.Admitidas with { NomeCivilDoLogin = userContext.NomeCompleto, NomeSocialDoLogin = userContext.NomeSocial },
    };

    private async Task<PreenchimentoAbertoDaConvocacao> LerAsync(
        FormularioDeUmaConvocacao pedido, ContextoDaVersaoFixada contexto, EnvioDasRespostas envio, CancellationToken cancellationToken)
    {
        string formulario = pedido.Pedido.Formulario.Codigo.Valor;
        PreenchimentoDoCandidato guardado = await preenchimentos.ObterConteudoAsync(
            pedido.Inscricao.Id, [formulario], pedido.Convocacao.Convocacao.Id, cancellationToken).ConfigureAwait(false);
        IReadOnlyList<SituacaoDoPreenchimentoDaConvocacao> situacoes = await preenchimentos
            .ListarSituacoesAsync(pedido.Inscricao.Id, cancellationToken).ConfigureAwait(false);
        return new(pedido, contexto, envio, PreenchimentoDaConvocacao.Abrir(
            pedido.Inscricao, pedido.Convocacao.ParaOPreenchimento(), formulario, guardado, situacoes, contexto.Admitidas));
    }
}

/// <summary>O preenchimento aberto, com a versão da chamada e o instante que decide o prazo.</summary>
public sealed record PreenchimentoAbertoDaConvocacao(
    FormularioDeUmaConvocacao Pedido, ContextoDaVersaoFixada Contexto, EnvioDasRespostas Envio, PreenchimentoDaConvocacao Preenchimento)
{
    /// <summary>Se o formulário não aceita novo envio porque o cadastro está em análise; só o envio o pergunta.</summary>
    public bool CadastroEmAnalise { get; init; }

    public MomentoDoPreenchimento Momento =>
        new(Pedido.Pedido.Prazo, Envio.Instante, Envio.Fuso) { CadastroEmAnalise = CadastroEmAnalise };

    /// <summary>O corpo com o número da CIN do titular, como o rascunho e o envio o conferem e gravam.</summary>
    public CorpoDoRascunho ComONumeroDaCinDoTitular(CorpoDoRascunho corpo)
    {
        ArgumentNullException.ThrowIfNull(corpo);

        return corpo with
        {
            Respostas = NumeroDaCinDoTitular.Aplicar(
                corpo.Respostas, Preenchimento.Conteudo.Preenchimento.Respostas, Contexto.Admitidas, Pedido.Inscricao.Titular),
        };
    }
}
