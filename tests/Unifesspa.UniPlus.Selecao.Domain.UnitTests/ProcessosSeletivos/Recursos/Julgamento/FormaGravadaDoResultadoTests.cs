namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Recursos.Julgamento;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

using static Unifesspa.UniPlus.Selecao.Domain.Enums.SentidoDoMotivo;

/// <summary>
/// O voto, a votação, a proposta e a decisão guardam o resultado em claro ou cifrado, nunca nas duas formas, e quem os tem em
/// memória continua a lê-lo.
/// </summary>
public sealed class FormaGravadaDoResultadoTests
{
    private static readonly byte[] Cifrado = [1, 2];
    private static readonly byte[] Hmac = [3, 4];

    private readonly DecisaoDeRecurso _decisao;
    private readonly PropostaDoJulgamento _proposta;
    private readonly VotacaoDoJulgamento _votacao;
    private readonly VotoDoJulgamento _voto;

    public FormaGravadaDoResultadoTests()
    {
        JulgamentoDeTeste teste = new();
        _decisao = teste.Concluir();
        _proposta = teste.Julgamento.PropostaAtual!;
        _votacao = _proposta.Votacao!;
        _voto = _proposta.Votos[0];
    }

    [Fact]
    public void RegistrosNovos_AntesDeGuardar_NaoTemNenhumaForma()
    {
        (_voto.SentidoEmClaro, _voto.ResultadoCifrado).Should().Be((null, null));
        (_votacao.SentidoApuradoEmClaro, _votacao.ResultadoCifrado).Should().Be((null, null));
        (_proposta.ItemMelhoraEmClaro, _proposta.ResultadoCifrado).Should().Be((null, null));
        (_decisao.SentidoEmClaro, _decisao.ResultadoCifrado).Should().Be((null, null));
    }

    [Fact]
    public void Voto_TrocaDeForma_FicaSoComAUltimaEConservaOSentido()
    {
        _voto.GuardarEmClaro();
        (_voto.SentidoEmClaro, _voto.ResultadoCifrado, _voto.ResultadoHmac).Should().Be((Favoravel, null, null));

        _voto.GuardarCifrado(Cifrado, Hmac);
        (_voto.SentidoEmClaro, _voto.ResultadoCifrado, _voto.ResultadoHmac).Should().Be((null, Cifrado, Hmac));

        _voto.GuardarEmClaro();
        (_voto.SentidoEmClaro, _voto.ResultadoCifrado, _voto.ResultadoHmac).Should().Be((Favoravel, null, null));
        _voto.Sentido.Should().Be(Favoravel);
    }

    [Fact]
    public void Votacao_TrocaDeForma_FicaSoComAUltimaEConservaAContagem()
    {
        _votacao.GuardarEmClaro();
        (_votacao.SentidoApuradoEmClaro, _votacao.FavoraveisEmClaro, _votacao.DesfavoraveisEmClaro).Should().Be((Favoravel, 2, 0));
        (_votacao.ResultadoCifrado, _votacao.ResultadoHmac).Should().Be((null, null));

        _votacao.GuardarCifrado(Cifrado, Hmac);
        (_votacao.SentidoApuradoEmClaro, _votacao.FavoraveisEmClaro, _votacao.DesfavoraveisEmClaro).Should().Be((null, null, null));
        (_votacao.ResultadoCifrado, _votacao.ResultadoHmac).Should().Be((Cifrado, Hmac));
        (_votacao.SentidoApurado, _votacao.Favoraveis, _votacao.Desfavoraveis).Should().Be((Favoravel, 2, 0));
    }

    [Fact]
    public void Proposta_TrocaDeForma_FicaSoComAUltimaEConservaOValor()
    {
        _proposta.GuardarEmClaro();
        (_proposta.ItemMelhoraEmClaro, _proposta.ResultadoCifrado, _proposta.ResultadoHmac).Should().Be((true, null, null));

        _proposta.GuardarCifrado(Cifrado, Hmac);
        (_proposta.ItemMelhoraEmClaro, _proposta.ResultadoCifrado, _proposta.ResultadoHmac).Should().Be((null, Cifrado, Hmac));
        _proposta.ItemMelhora.Should().BeTrue();
    }

    [Fact]
    public void Decisao_TrocaDeForma_FicaSoComAUltimaEConservaOSentidoEOMotivo()
    {
        Guid motivoId = _decisao.MotivoId;

        _decisao.GuardarEmClaro();
        (_decisao.SentidoEmClaro, _decisao.MotivoIdEmClaro, _decisao.ResultadoCifrado, _decisao.ResultadoHmac)
            .Should().Be((Favoravel, motivoId, null, null));

        _decisao.GuardarCifrado(Cifrado, Hmac);
        (_decisao.SentidoEmClaro, _decisao.MotivoIdEmClaro, _decisao.ResultadoCifrado, _decisao.ResultadoHmac)
            .Should().Be((null, null, Cifrado, Hmac));
        (_decisao.Sentido, _decisao.MotivoId).Should().Be((Favoravel, motivoId));
    }

    [Fact]
    public void Restaurar_VotoEVotacaoCifrados_PassamALerOValorDecifrado()
    {
        _voto.GuardarCifrado(Cifrado, Hmac);
        _votacao.GuardarCifrado(Cifrado, Hmac);

        _voto.Restaurar(Desfavoravel);
        _votacao.Restaurar(Desfavoravel, 1, 2);

        _voto.Sentido.Should().Be(Desfavoravel);
        (_votacao.SentidoApurado, _votacao.Favoraveis, _votacao.Desfavoraveis).Should().Be((Desfavoravel, 1, 2));
    }

    [Fact]
    public void Restaurar_PropostaEDecisaoCifradas_PassamALerOValorDecifrado()
    {
        Guid motivoId = Guid.CreateVersion7();
        _proposta.GuardarCifrado(Cifrado, Hmac);
        _decisao.GuardarCifrado(Cifrado, Hmac);

        _proposta.Restaurar(false);
        _decisao.Restaurar(Desfavoravel, motivoId);

        _proposta.ItemMelhora.Should().BeFalse();
        (_decisao.Sentido, _decisao.MotivoId).Should().Be((Desfavoravel, motivoId));
    }

    [Fact]
    public void Restaurar_RegistroQueNaoEstaCifrado_Lanca()
    {
        FluentActions.Invoking(() => _voto.Restaurar(Favoravel)).Should().Throw<InvalidOperationException>();
        FluentActions.Invoking(() => _votacao.Restaurar(Favoravel, 1, 0)).Should().Throw<InvalidOperationException>();
        FluentActions.Invoking(() => _proposta.Restaurar(true)).Should().Throw<InvalidOperationException>();
        FluentActions.Invoking(() => _decisao.Restaurar(Favoravel, Guid.CreateVersion7())).Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void Voto_DeQuemDeixouOLugar_NaoTemSentidoEmNenhumaForma()
    {
        VotoDoJulgamento deixado = VotoDoJulgamento.Criar(
            _proposta.Id, new(Guid.CreateVersion7(), Guid.CreateVersion7(), FuncaoNaBanca.Integrante), 2, null, new("emissor", "conta"), _voto.RegistradoEm);

        deixado.GuardarEmClaro();

        (deixado.DeixouOLugar, deixado.Sentido, deixado.SentidoEmClaro, deixado.ResultadoCifrado).Should().Be((true, null, null, null));
        FluentActions.Invoking(() => deixado.GuardarCifrado(Cifrado, Hmac)).Should().Throw<InvalidOperationException>();
    }
}
