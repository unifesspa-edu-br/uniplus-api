namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;

using System.Buffers.Binary;
using System.Diagnostics;

using Unifesspa.UniPlus.Infrastructure.Core.Cryptography;
using Unifesspa.UniPlus.Kernel.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Cryptography;

/// <summary>
/// Dá forma gravada ao que revela o resultado do julgamento: a proposta, os votos, a votação e a decisão. É o único lugar que
/// o cifra e o decifra. Grava na forma que o julgamento exige e lê na forma em que a linha está.
/// </summary>
/// <remarks>
/// O valor cifrado tem o comprimento do conteúdo mais um acréscimo fixo. Por isso o conteúdo tem tamanho fixo em cada tabela:
/// pelo comprimento, favorável e desfavorável seriam distinguíveis. A disposição dos bytes e os números de
/// <see cref="SentidoDoMotivo"/> fazem parte do que já está gravado e não mudam.
/// </remarks>
internal sealed class ResultadoGuardadoDoJulgamento(IUniPlusEncryptionService encryption, IUniPlusBlindIndexService blindIndex)
{
    private const int TamanhoDoSentido = sizeof(byte);
    private const int TamanhoDaVotacao = TamanhoDoSentido + sizeof(int) + sizeof(int);
    private const int TamanhoDoIdentificador = 16;

    private readonly CifraPresaAoRegistro _propostas = new(encryption, blindIndex, "proposta_do_julgamento");
    private readonly CifraPresaAoRegistro _votos = new(encryption, blindIndex, "voto_do_julgamento");
    private readonly CifraPresaAoRegistro _votacoes = new(encryption, blindIndex, "votacao_do_julgamento");
    private readonly CifraPresaAoRegistro _decisoes = new(encryption, blindIndex, "decisao_de_recurso");

    /// <param name="julgamento">O julgamento, que diz se o resultado dele se cifra.</param>
    /// <param name="seraIncluido">Se o registro ainda não está no banco. Os já gravados não mudam de forma.</param>
    /// <param name="cancellationToken">Cancela a cifra.</param>
    public async Task GuardarAsync(JulgamentoDeRecurso julgamento, Func<IForensicEntity, bool> seraIncluido, CancellationToken cancellationToken)
    {
        foreach (IForensicEntity registro in RegistrosComResultado(julgamento).Where(seraIncluido))
        {
            if (julgamento.ResultadoExigeCifra)
            {
                await CifrarAsync(registro, cancellationToken).ConfigureAwait(false);
            }
            else
            {
                GuardarEmClaro(registro);
            }
        }
    }

    /// <summary>Devolve ao julgamento lido o que está cifrado; lança exceção se o conteúdo não for da linha em que está.</summary>
    public async Task RestaurarAsync(JulgamentoDeRecurso julgamento, CancellationToken cancellationToken)
    {
        foreach (IForensicEntity registro in RegistrosComResultado(julgamento))
        {
            await RestaurarAsync(registro, cancellationToken).ConfigureAwait(false);
        }
    }

    // O registro de quem deixou o lugar não tem voto a proteger.
    private static IEnumerable<IForensicEntity> RegistrosComResultado(JulgamentoDeRecurso julgamento)
    {
        foreach (PropostaDoJulgamento proposta in julgamento.Propostas)
        {
            yield return proposta;
            foreach (VotoDoJulgamento voto in proposta.Votos.Where(static voto => !voto.DeixouOLugar)) { yield return voto; }
            if (proposta.Votacao is { } votacao) { yield return votacao; }
        }

        if (julgamento.Decisao is { } decisao) { yield return decisao; }
    }

    private static void GuardarEmClaro(IForensicEntity registro)
    {
        switch (registro)
        {
            case PropostaDoJulgamento proposta: proposta.GuardarEmClaro(); break;
            case VotoDoJulgamento voto: voto.GuardarEmClaro(); break;
            case VotacaoDoJulgamento votacao: votacao.GuardarEmClaro(); break;
            case DecisaoDeRecurso decisao: decisao.GuardarEmClaro(); break;
            default: throw new UnreachableException($"Registro sem resultado: {registro.GetType().Name}.");
        }
    }

    private Task CifrarAsync(IForensicEntity registro, CancellationToken cancellationToken) => registro switch
    {
        PropostaDoJulgamento proposta => CifrarAsync(
            _propostas, proposta.Id, [Convert.ToByte(proposta.ItemMelhora)], proposta.GuardarCifrado, cancellationToken),
        VotoDoJulgamento voto => CifrarAsync(_votos, voto.Id, [(byte)voto.Sentido!.Value], voto.GuardarCifrado, cancellationToken),
        VotacaoDoJulgamento votacao => CifrarAsync(_votacoes, votacao.Id, Conteudo(votacao), votacao.GuardarCifrado, cancellationToken),
        DecisaoDeRecurso decisao => CifrarAsync(_decisoes, decisao.Id, Conteudo(decisao), decisao.GuardarCifrado, cancellationToken),
        _ => throw new UnreachableException($"Registro sem resultado: {registro.GetType().Name}."),
    };

    private static async Task CifrarAsync(
        CifraPresaAoRegistro cifra, Guid id, byte[] conteudo, Action<byte[], byte[]> guardar, CancellationToken cancellationToken)
    {
        ConteudoCifradoDoRegistro cifrado = await cifra.CifrarAsync(id, conteudo, cancellationToken).ConfigureAwait(false);
        guardar(cifrado.Cifrado, cifrado.Hmac);
    }

    private Task RestaurarAsync(IForensicEntity registro, CancellationToken cancellationToken) => registro switch
    {
        PropostaDoJulgamento { ResultadoCifrado: { } cifrado } proposta => RestaurarAsync(
            _propostas, proposta.Id, new(cifrado, proposta.ResultadoHmac!), conteudo => Restaurar(proposta, conteudo), cancellationToken),
        VotoDoJulgamento { ResultadoCifrado: { } cifrado } voto => RestaurarAsync(
            _votos, voto.Id, new(cifrado, voto.ResultadoHmac!), conteudo => voto.Restaurar(Sentido(conteudo)), cancellationToken),
        VotacaoDoJulgamento { ResultadoCifrado: { } cifrado } votacao => RestaurarAsync(
            _votacoes, votacao.Id, new(cifrado, votacao.ResultadoHmac!), conteudo => Restaurar(votacao, conteudo), cancellationToken),
        DecisaoDeRecurso { ResultadoCifrado: { } cifrado } decisao => RestaurarAsync(
            _decisoes, decisao.Id, new(cifrado, decisao.ResultadoHmac!), conteudo => Restaurar(decisao, conteudo), cancellationToken),
        _ => Task.CompletedTask,
    };

    private static async Task RestaurarAsync(
        CifraPresaAoRegistro cifra, Guid id, ConteudoCifradoDoRegistro gravado, Action<byte[]> restaurar, CancellationToken cancellationToken) =>
        restaurar(await cifra.DecifrarAsync(id, gravado, cancellationToken).ConfigureAwait(false));

    private static byte[] Conteudo(VotacaoDoJulgamento votacao)
    {
        byte[] conteudo = new byte[TamanhoDaVotacao];
        conteudo[0] = (byte)votacao.SentidoApurado;
        BinaryPrimitives.WriteInt32BigEndian(conteudo.AsSpan(TamanhoDoSentido), votacao.Favoraveis);
        BinaryPrimitives.WriteInt32BigEndian(conteudo.AsSpan(TamanhoDoSentido + sizeof(int)), votacao.Desfavoraveis);
        return conteudo;
    }

    private static byte[] Conteudo(DecisaoDeRecurso decisao) =>
        [(byte)decisao.Sentido, .. decisao.MotivoId.ToByteArray(bigEndian: true)];

    private static void Restaurar(PropostaDoJulgamento proposta, byte[] conteudo) => proposta.Restaurar(conteudo[0] == 1);

    private static void Restaurar(VotacaoDoJulgamento votacao, byte[] conteudo) => votacao.Restaurar(
        Sentido(conteudo),
        BinaryPrimitives.ReadInt32BigEndian(conteudo.AsSpan(TamanhoDoSentido)),
        BinaryPrimitives.ReadInt32BigEndian(conteudo.AsSpan(TamanhoDoSentido + sizeof(int))));

    private static void Restaurar(DecisaoDeRecurso decisao, byte[] conteudo) =>
        decisao.Restaurar(Sentido(conteudo), new Guid(conteudo.AsSpan(TamanhoDoSentido, TamanhoDoIdentificador), bigEndian: true));

    private static SentidoDoMotivo Sentido(byte[] conteudo) => (SentidoDoMotivo)conteudo[0] is var sentido && Enum.IsDefined(sentido)
        ? sentido
        : throw new InvalidOperationException("O sentido decifrado do julgamento não existe.");
}
