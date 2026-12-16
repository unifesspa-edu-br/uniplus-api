namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento;

using AwesomeAssertions;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using Xunit;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento.DocumentoLidoDeTeste;

public sealed class BancasIncluidasNaRetificacaoTests
{
    [Fact]
    public void Ler_BancasNovasNaFase_PreservaComposicaoERegra()
    {
        ConfiguracaoDeclarada configuracao = Configuracao(Ler(Documento(Fase(0, "fase"))));
        CadastrosCitadosNoDocumento cadastros = CadastrosDasBancas();
        BancaNoDocumento[] bancas = [Banca(0, "recurso", "RECURSO", [], Votacao()), Banca(1, "hetero1", "HETERO", [], Votacao()),
            Banca(2, "hetero2", "HETERO", [], Votacao()), Banca(3, "bio1", "BIO", [], Votacao()), Banca(4, "bio2", "BIO", [], Votacao())];
        BancasIncluidasLidas lidas = BancasIncluidasNaRetificacao.Ler(Documento(Fase(0, "fase") with { Bancas = bancas }), cadastros, configuracao);
        lidas.DasFases["fase"].Should().HaveCount(5);
        lidas.DasFases["fase"].Select(b => b.Item.RegraDeDeliberacao!).Should()
            .OnlyContain(regra => regra.Integrantes == 3 && regra.Suplentes == 1 && regra.Quorum == 2);
        lidas.Origem.PartesRecusadas.Should().BeEmpty();
    }

    [Fact]
    public void Ler_CausasIndependentesNaBanca_AcumulaPonteiros()
    {
        ConfiguracaoDeclarada configuracao = Configuracao(Ler(Documento(Fase(0, "fase"))));
        BancaNoDocumento banca = Banca(2, "nova", "AUSENTE", ["AUSENTE"], Votacao() with { Suplentes = -1 });
        BancasIncluidasLidas lidas = BancasIncluidasNaRetificacao.Ler(Documento(Fase(4, "fase") with { Bancas = [banca] }), Cadastros(), configuracao);
        lidas.DasFases["fase"].Should().BeEmpty();
        lidas.Origem.PartesRecusadas.Select(p => p.Causa.Field).Should().Equal(
            "/cronograma/fases/4/bancasRequeridas/2/tipoBancaCodigo", "/cronograma/fases/4/bancasRequeridas/2/categoriasDocumentoCodigos/0",
            "/cronograma/fases/4/bancasRequeridas/2/regraDeDeliberacao/suplentes");
    }

    [Fact]
    public void Ler_BancaRecusadaNaEtapa_PreservaPonteiroDoDocumento()
    {
        DeclaracoesDoDocumento original = ConfiguracaoLidaDeTeste.DocumentoComMotivos();
        ConfiguracaoDeclarada configuracao = ConfiguracaoLidaDeTeste.LerConfiguracao(original).Configuracao;
        EtapaNoDocumento etapa = original.Etapas.Single() with
        { PosicaoNoDocumento = 3, Bancas = [Banca(2, "nova", "AUSENTE", [], Votacao())] };
        BancasIncluidasLidas lidas = BancasIncluidasNaRetificacao.Ler(original with { Etapas = [etapa] }, Cadastros(), configuracao);
        lidas.DasEtapas[etapa.Chave].Should().BeEmpty();
        lidas.Origem.PartesRecusadas.Should().ContainSingle().Which.Causa.Field.Should().Be("/etapas/3/bancas/2/tipoBancaCodigo");
    }

    private static CadastrosCitadosNoDocumento CadastrosDasBancas()
    {
        return new(LidoEm)
        {
            VagasEExigencias = Cadastros().VagasEExigencias,
            TiposDeBanca = new Dictionary<string, TipoDeBancaCopiado>
            {
                ["RECURSO"] = TiposDeBancaCopiadosDeTeste.DeRecursos(),
                ["HETERO"] = TiposDeBancaCopiadosDeTeste.De(TipoDeBanca.Heteroidentificacao),
                ["BIO"] = TiposDeBancaCopiadosDeTeste.De(TipoDeBanca.AvaliacaoBiopsicossocial),
            },
        };
    }

    private static DeclaracaoDaDeliberacao Votacao() => new("COLEGIADA_COM_VOTACAO", 3, 1,
        new(2, "MAIORIA_ABSOLUTA", "VOTO_DA_PRESIDENCIA", "PRESIDENCIA_NO_QUORUM", null));
}
