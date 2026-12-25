namespace Unifesspa.UniPlus.Selecao.Domain.VotacaoNasBancas;

using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>O que o voto guarda cifrado além das marcações.</summary>
/// <param name="VotoId">O registro a que o conteúdo pertence.</param>
/// <param name="Sentido">Favorável ou desfavorável à pessoa avaliada.</param>
/// <param name="Observacao">A observação que a pessoa registrou junto do voto.</param>
public sealed record ConteudoDoVoto(Guid VotoId, SentidoDoMotivo Sentido, string Observacao)
{
    public override string ToString() => nameof(ConteudoDoVoto);
}

/// <summary>Tudo o que um voto diz, antes de cifrado ou depois de decifrado.</summary>
/// <param name="Conteudo">O sentido e a observação.</param>
/// <param name="Marcacoes">As respostas da lista de conferência.</param>
/// <param name="ComprovantesLidos">Os comprovantes dos envios que quem vota leu, guardados sem repetição e em ordem.</param>
public sealed record VotoEmClaro(ConteudoDoVoto Conteudo, ConteudoDasMarcacoes Marcacoes, IReadOnlyList<Guid> ComprovantesLidos)
{
    public IReadOnlyList<Guid> ComprovantesLidos { get; } = [.. ComprovantesLidos.Distinct().Order()];

    /// <summary>Se os dois votos dizem o mesmo: sentido, observação, cada marcação, a escolha de lista e os comprovantes lidos.</summary>
    public bool TemOMesmoConteudoQue(VotoEmClaro outro)
    {
        ArgumentNullException.ThrowIfNull(outro);
        return Conteudo with { VotoId = outro.Conteudo.VotoId } == outro.Conteudo
            && Marcacoes.EscolhaDaListaId == outro.Marcacoes.EscolhaDaListaId
            && Marcacoes.Marcacoes.SequenceEqual(outro.Marcacoes.Marcacoes)
            && ComprovantesLidos.SequenceEqual(outro.ComprovantesLidos);
    }

    public override string ToString() => nameof(VotoEmClaro);
}

/// <summary>O voto pronto para gravar.</summary>
/// <param name="EmClaro">O que o voto diz.</param>
/// <param name="ConteudoCifrado">O <see cref="ConteudoDoVoto"/> cifrado.</param>
/// <param name="MarcacoesCifradas">O <see cref="ConteudoDasMarcacoes"/> cifrado.</param>
public sealed record VotoPreparado(
    VotoEmClaro EmClaro, TextoSensivelCifrado ConteudoCifrado, ConteudoCifradoDasMarcacoes MarcacoesCifradas)
{
    public override string ToString() => nameof(VotoPreparado);
}
