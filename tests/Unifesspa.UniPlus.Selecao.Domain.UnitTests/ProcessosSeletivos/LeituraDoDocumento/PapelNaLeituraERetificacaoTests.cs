namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento;

using AwesomeAssertions;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento.ConfiguracaoLidaDeTeste;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento.EtapasLidasDeTeste;

public sealed class PapelNaLeituraERetificacaoTests
{
    [Fact]
    public void Ler_DuasEtapasComBancasErradasERecusaIndependente_OrdenaCamposECodigos()
    {
        EtapaNoDocumento primeira = Conferencia(0, "primeira") with { Bancas = [BancaDaEtapa(0, "a", "ERRADA")] };
        EtapaNoDocumento segunda = Conferencia(1, "segunda") with { Bancas = [BancaDaEtapa(0, "b", "AUSENTE"), BancaDaEtapa(1, "c", "ERRADA")] };
        ConfiguracaoLida lida = ConfiguracaoLida.Ler(DocumentoComMotivos() with { Etapas = [primeira, segunda] }, Cadastros(), 1, 100);
        PartesRecusadas(lida).Should().Equal(
            ("/etapas/0/bancas/0/tipoBancaCodigo", BancaErrorCodes.PapelIncompativelComEtapaDeConferencia),
            ("/etapas/1/bancas/0/tipoBancaCodigo", "EtapaProcesso.TipoBancaNaoEncontradoOuInativo"),
            ("/etapas/1/bancas/1/tipoBancaCodigo", BancaErrorCodes.PapelIncompativelComEtapaDeConferencia));
    }

    [Theory]
    [InlineData("ERRADA", false)]
    [InlineData("CERTA", true)]
    public void Ler_RetificacaoIncluiBancaNaConferencia_ConferePapel(string codigo, bool aceita)
    {
        DeclaracoesDoDocumento original = DocumentoComMotivos() with { Etapas = [Conferencia(0, "conferencia")] };
        ConfiguracaoDeclarada configuracao = ConfiguracaoLida.Ler(original, Cadastros(), 1, 100).Configuracao;
        EtapaNoDocumento etapa = original.Etapas.Single() with { Bancas = [BancaDaEtapa(0, "nova", codigo)] };
        BancasIncluidasLidas lidas = BancasIncluidasNaRetificacao.Ler(original with { Etapas = [etapa] }, Cadastros(), configuracao);
        lidas.DasEtapas[etapa.Chave].Count.Should().Be(aceita ? 1 : 0);
        (string?, string)[] esperado = aceita ? [] : [("/etapas/0/bancas/0/tipoBancaCodigo", BancaErrorCodes.PapelIncompativelComEtapaDeConferencia)];
        lidas.Origem.PartesRecusadas.Select(static p => (p.Causa.Field, p.Causa.Error.Code)).Should().Equal(esperado);
    }

    private static EtapaNoDocumento Conferencia(int posicao, string chave)
    {
        EtapaNoDocumento etapa = Etapa(posicao, chave, "CONF");
        return etapa with { Identificacao = etapa.Identificacao with { Carater = CaraterEtapa.Conferencia, Peso = null }, Avaliacao = new(null, null, null, null, [], []) };
    }

    private static CadastrosCitadosNoDocumento Cadastros()
    {
        CadastrosCitadosNoDocumento baseDados = CadastrosDaConfiguracaoLida();
        return new(baseDados.LidoEm)
        {
            VagasEExigencias = baseDados.VagasEExigencias,
            Unidades = baseDados.Unidades,
            TiposDeProcesso = baseDados.TiposDeProcesso,
            TiposFase = baseDados.TiposFase,
            CategoriasDeDocumento = baseDados.CategoriasDeDocumento,
            Localidades = baseDados.Localidades,
            Catalogo = baseDados.Catalogo,
            TiposDeEtapa = new Dictionary<string, TipoEtapaSnapshot> { ["CONF"] = TipoEtapaSnapshot.CriarComCaracteristicas(Guid.NewGuid(), "CONF", "Conferência", new(false, false, false, false, true)).Value! },
            TiposDeBanca = new Dictionary<string, TipoDeBancaCopiado> { ["ERRADA"] = Tipo(PapelDaBanca.AvaliaOMerito), ["CERTA"] = Tipo(PapelDaBanca.ConfereEPedeReenvio) },
        };
    }

    private static TipoDeBancaCopiado Tipo(PapelDaBanca papel) => new(Guid.NewGuid(), TipoDeBanca.Entrevista, "Entrevista", papel, false, false, []);
}
