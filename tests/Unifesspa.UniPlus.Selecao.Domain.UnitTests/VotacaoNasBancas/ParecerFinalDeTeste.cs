namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.VotacaoNasBancas;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.VotacaoNasBancas;

// A classificação tem um tipo com o mesmo nome; aqui é o parecer da banca sobre o cadastro.
using ParecerVigente = Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.AnaliseDosDocumentos.ParecerVigente;

/// <summary>Um parecer final fictício, com um motivo de cada sentido no edital.</summary>
internal static class ParecerFinalDeTeste
{
    internal static readonly Guid MotivoFavoravel = Guid.CreateVersion7();
    internal static readonly Guid MotivoDesfavoravel = Guid.CreateVersion7();

    internal static readonly IReadOnlyList<MotivoDoParecer> Motivos =
        [new(MotivoFavoravel, SentidoDoMotivo.Favoravel), new(MotivoDesfavoravel, SentidoDoMotivo.Desfavoravel)];

    internal static ParecerFinalInformado Parecer(
        string? fundamentacao = "Os documentos atendem ao edital.", Guid? motivo = null, params string?[] itensDoEdital) =>
        new(motivo ?? MotivoFavoravel, fundamentacao, itensDoEdital);

    /// <summary>O parecer conferido com um conteúdo cifrado fictício.</summary>
    internal static ParecerFinalPreparado Preparado(ParecerFinalInformado informado, SentidoDoMotivo sentido)
    {
        ParecerEmClaro claro = informado.EmClaro(Motivos, sentido);
        return new(claro, new(claro.Conteudo.ParecerId, ConteudoCifradoDoParecer.Reidratar([1]), [],
            ConteudoCifradoDasMarcacoes.Reidratar([2])));
    }

    /// <summary>O pedido como chega ao domínio: o parecer só vem preparado quando o conteúdo é aceito e há sentido apurado.</summary>
    internal static PedidoDeParecerFinal Pedido(VotacoesDaAvaliacao votacoes, ParecerFinalInformado? informado = null,
        int numero = 1, ParecerVigente? vigente = null, IReadOnlyList<Guid>? lidos = null, params FieldError[] daSituacao)
    {
        ParecerFinalInformado enviado = informado ?? Parecer();
        ParecerFinalPreparado? preparado = votacoes.SentidoDaDecisao is { } sentido
            && enviado.Recusas(Motivos).Count == 0 && enviado.RecusasPeloSentido(Motivos, sentido).Count == 0
                ? Preparado(enviado, sentido)
                : null;
        return new(numero, enviado, Motivos, daSituacao, lidos ?? AvaliacaoEmVotacaoDeTeste.Comprovantes, preparado, vigente);
    }
}
