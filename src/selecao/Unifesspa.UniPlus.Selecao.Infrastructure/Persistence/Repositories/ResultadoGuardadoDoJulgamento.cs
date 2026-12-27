namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;

using System.Buffers.Binary;
using System.Diagnostics;
using System.Text;

using Unifesspa.UniPlus.Infrastructure.Core.Cryptography;
using Unifesspa.UniPlus.Kernel.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Cryptography;

/// <summary>
/// Cifra e decifra o que revela o resultado do julgamento, em todo julgamento: a proposta, os votos, a votação e a decisão.
/// É o único lugar que o faz.
/// </summary>
/// <remarks>
/// Nas propostas, nos votos e nas votações o conteúdo tem tamanho fixo em cada tabela. Na decisão ele tem a forma de
/// <see cref="ConteudoCompletadoEmBlocos"/>, com blocos de 1.024 bytes: o cabeçalho traz o sentido, o motivo e o ato, e o texto
/// traz os itens do edital, um por linha. A disposição dos bytes e os números de <see cref="SentidoDoMotivo"/> fazem parte do
/// que já está gravado e não mudam.
/// </remarks>
internal sealed class ResultadoGuardadoDoJulgamento(IUniPlusEncryptionService encryption, IUniPlusBlindIndexService blindIndex)
{
    private const int TamanhoDoSentido = sizeof(byte);
    private const int TamanhoDaVotacao = TamanhoDoSentido + sizeof(int) + sizeof(int);
    private const int TamanhoDoIdentificador = 16;
    private const int TamanhoDoBlocoDaDecisao = 1024;
    private const char SeparadorDosItens = '\n';

    private readonly CifraPresaAoRegistro _propostas = new(encryption, blindIndex, "proposta_do_julgamento");
    private readonly CifraPresaAoRegistro _votos = new(encryption, blindIndex, "voto_do_julgamento");
    private readonly CifraPresaAoRegistro _votacoes = new(encryption, blindIndex, "votacao_do_julgamento");
    private readonly CifraPresaAoRegistro _decisoes = new(encryption, blindIndex, "decisao_de_recurso");

    /// <param name="julgamento">O julgamento a gravar.</param>
    /// <param name="seraIncluido">Se o registro ainda não está no banco. Os já gravados não se cifram de novo.</param>
    /// <param name="cancellationToken">Cancela a cifra.</param>
    public async Task GuardarAsync(JulgamentoDeRecurso julgamento, Func<IForensicEntity, bool> seraIncluido, CancellationToken cancellationToken)
    {
        foreach (IForensicEntity registro in RegistrosComResultado(julgamento).Where(seraIncluido))
        {
            await CifrarAsync(registro, cancellationToken).ConfigureAwait(false);
        }
    }

    /// <summary>Devolve ao julgamento lido o que está cifrado; lança exceção se o conteúdo não for da linha em que está.</summary>
    public Task RestaurarAsync(JulgamentoDeRecurso julgamento, CancellationToken cancellationToken) =>
        CifraEmParalelo.ExecutarAsync<IForensicEntity, IForensicEntity>(
            [.. RegistrosComResultado(julgamento)], RestaurarAsync, cancellationToken);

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

    internal async Task<IForensicEntity> RestaurarAsync(IForensicEntity registro, CancellationToken cancellationToken)
    {
        await (registro switch
        {
            PropostaDoJulgamento proposta => RestaurarAsync(_propostas, proposta.Id,
                new(proposta.ResultadoCifrado!, proposta.ResultadoHmac!), conteudo => Restaurar(proposta, conteudo), cancellationToken),
            VotoDoJulgamento voto => RestaurarAsync(_votos, voto.Id,
                new(voto.ResultadoCifrado!, voto.ResultadoHmac!), conteudo => voto.Restaurar(Sentido(conteudo)), cancellationToken),
            VotacaoDoJulgamento votacao => RestaurarAsync(_votacoes, votacao.Id,
                new(votacao.ResultadoCifrado!, votacao.ResultadoHmac!), conteudo => Restaurar(votacao, conteudo), cancellationToken),
            DecisaoDeRecurso decisao => RestaurarAsync(_decisoes, decisao.Id,
                new(decisao.ResultadoCifrado!, decisao.ResultadoHmac!), conteudo => Restaurar(decisao, conteudo), cancellationToken),
            _ => throw new UnreachableException($"Registro sem resultado: {registro.GetType().Name}."),
        }).ConfigureAwait(false);
        return registro;
    }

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

    // Sem ato, os bytes dele vão zerados.
    private static byte[] Conteudo(DecisaoDeRecurso decisao)
    {
        byte[] cabecalho =
        [
            (byte)decisao.Sentido,
            .. decisao.MotivoId.ToByteArray(bigEndian: true),
            .. (decisao.AtoQueAtendeuId ?? Guid.Empty).ToByteArray(bigEndian: true),
        ];
        byte[] itens = Encoding.UTF8.GetBytes(string.Join(SeparadorDosItens, decisao.ItensDoEdital));
        return new ConteudoCompletadoEmBlocos(cabecalho, itens).ParaBytes(TamanhoDoBlocoDaDecisao);
    }

    private static void Restaurar(PropostaDoJulgamento proposta, byte[] conteudo) => proposta.Restaurar(conteudo[0] == 1);

    private static void Restaurar(VotacaoDoJulgamento votacao, byte[] conteudo) => votacao.Restaurar(
        Sentido(conteudo),
        BinaryPrimitives.ReadInt32BigEndian(conteudo.AsSpan(TamanhoDoSentido)),
        BinaryPrimitives.ReadInt32BigEndian(conteudo.AsSpan(TamanhoDoSentido + sizeof(int))));

    private static void Restaurar(DecisaoDeRecurso decisao, byte[] conteudo)
    {
        ConteudoCompletadoEmBlocos gravado = ConteudoCompletadoEmBlocos.DeBytes(conteudo);
        byte[] cabecalho = gravado.Cabecalho;
        Guid atoId = Identificador(cabecalho, TamanhoDoSentido + TamanhoDoIdentificador);
        decisao.Restaurar(Sentido(cabecalho), Identificador(cabecalho, TamanhoDoSentido), atoId == Guid.Empty ? null : atoId,
            Encoding.UTF8.GetString(gravado.Texto).Split(SeparadorDosItens, StringSplitOptions.RemoveEmptyEntries));
    }

    private static Guid Identificador(byte[] conteudo, int inicio) =>
        new(conteudo.AsSpan(inicio, TamanhoDoIdentificador), bigEndian: true);

    private static SentidoDoMotivo Sentido(byte[] conteudo) => (SentidoDoMotivo)conteudo[0] is var sentido && Enum.IsDefined(sentido)
        ? sentido
        : throw new InvalidOperationException("O sentido decifrado do julgamento não existe.");
}
