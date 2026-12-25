namespace Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;

/// <summary>
/// O que a banca informa para dar o mesmo parecer sobre a classificação a uma ou mais inscrições. Não traz o resultado, que vem do cálculo.
/// </summary>
public sealed class PedidoDoParecer
{
    private const string CampoDosItens = "itensDescumpridos";

    public PedidoDoParecer(IReadOnlyList<Guid>? inscricaoIds, Guid motivoId, IReadOnlyList<string?>? itensDescumpridos, string? textoComplementar)
    {
        Inscricoes = new(inscricaoIds);
        MotivoId = motivoId;
        ItensDescumpridos = Array.AsReadOnly<string?>([.. itensDescumpridos ?? []]);
        TextoComplementar = textoComplementar;
    }

    public InscricoesDoPedidoDeParecer Inscricoes { get; }
    public Guid MotivoId { get; }

    /// <summary>Como foram digitados, ainda sem conferência; <see cref="ConferirItens"/> dá os que se gravam.</summary>
    public IReadOnlyList<string?> ItensDescumpridos { get; }

    /// <summary>Em claro, só até ser cifrado para gravar.</summary>
    public string? TextoComplementar { get; }

    /// <summary>Os itens do edital como se gravam, ou as recusas deles.</summary>
    public Result<ItensDoEditalDescumpridos> ConferirItens() => ItensDoEditalDescumpridos.Criar(ItensDescumpridos, CampoDosItens);

    /// <summary>As recusas que dependem só do que foi informado, todas juntas: inscrições, texto, itens e motivo.</summary>
    public IReadOnlyList<FieldError> RecusasDaDeclaracao()
    {
        List<FieldError> recusas = [.. Inscricoes.Recusas()];
        if (TextoComplementarDoParecer.RecusaDoConteudo(TextoComplementar) is { } recusaDoTexto)
            recusas.Add(recusaDoTexto);
        recusas.AddRange(ConferirItens().Errors);
        if (MotivoId == Guid.Empty)
            recusas.Add(Recusa("motivoId", ParecerDaInscricaoErrorCodes.MotivoNaoInformado, "Informe o motivo do parecer."));
        return recusas;
    }

    /// <summary>As recusas do que o sentido do motivo não admite. Só se confere quando o motivo foi aceito.</summary>
    public IReadOnlyList<FieldError> RecusasDoSentido(SentidoDoMotivo sentidoDoMotivo)
    {
        if (ParecerDaClassificacao.AdmiteTextoEItens(sentidoDoMotivo))
            return [];
        List<FieldError> recusas = [];
        if (ItensDescumpridos.Count > 0)
            recusas.Add(new(CampoDosItens, ParecerDaBancaErrors.ItensDoEditalNaoAdmitidos()));
        if (TextoComplementar is not null)
            recusas.Add(Recusa(TextoComplementarDoParecer.Campo, ParecerDaInscricaoErrorCodes.TextoNaoAdmitidoNoDeferimento,
                "O texto complementar não é admitido no parecer favorável."));
        return recusas;
    }

    /// <summary>Se as pessoas do pedido com resultado desfavorável não têm todas as mesmas causas, uma só recusa, sem dizer quais são elas.</summary>
    /// <param name="calculo">O cálculo, com as participações das inscrições do pedido, as edições e as eliminações delas carregadas.</param>
    public FieldError? RecusaDasCausas(CalculoDaClassificacao calculo)
    {
        SituacaoDaPessoaNoCalculo[] desfavoraveis = [.. SituacaoDaPessoaNoCalculo.DasPessoas(calculo, Inscricoes.Ids)
            .Where(static situacao => situacao.Sentido == SentidoDoMotivo.Desfavoravel)];
        return desfavoraveis.All(situacao => situacao.Causas.SetEquals(desfavoraveis[0].Causas))
            ? null
            : Recusa(InscricoesDoPedidoDeParecer.Campo, ParecerDaClassificacaoErrorCodes.CausasDiferentes,
                "Num mesmo pedido, as pessoas eliminadas precisam ter as mesmas causas.");
    }

    public override string ToString() => nameof(PedidoDoParecer);

    private static FieldError Recusa(string campo, string codigo, string mensagem) => new(campo, new DomainError(codigo, mensagem));
}
