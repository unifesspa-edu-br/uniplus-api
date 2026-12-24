namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Commands.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using Banca = Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas.AtuacaoEmBancaParalela.BancaResolvida;

public sealed class BancasResolvidasDaConfiguracaoTests
{
    [Fact]
    public void Das_BancasDaFase_GuardamFaseTipoEFiltroSemDeclaracao()
    {
        BancaRequerida segunda = BancasDeTeste.DaFase(TipoDeBanca.HomologacaoDasInscricoes, ChaveLocal.Criar("homologacao_2").Value!);
        ProcessoSeletivo processo = ProcessoSeletivoConformeBuilder.Criar("PS 2026 — SiSU", [segunda], out Guid faseId);
        processo.IdentidadesDasBancas.Single(banca => banca.Chave == segunda.Chave).ConciliarDeclaracao(new ConferenciaDaBancaDeclarada(segunda.Chave, null, []));
        EnvelopeReidratado publicada = ApoioDoFormularioApresentado.EnvelopeDoProcesso(processo, []);

        BancasResolvidasDaConfiguracao bancas = BancasResolvidasDaConfiguracao.Das(publicada.Configuracao);

        Banca resolvida = bancas.Buscar(segunda.Id)!;
        resolvida.Should().NotBeNull();
        resolvida.FaseId.Should().Be(faseId);
        resolvida.EtapaId.Should().BeNull();
        resolvida.Tipo.Should().Be(TipoDeBanca.HomologacaoDasInscricoes);
        resolvida.Filtro.Declarado.Should().BeFalse();
        processo.IdentidadesDasBancas.Select(identidade => bancas.Buscar(identidade.Id)!.FaseId).Distinct().Should().Equal(faseId);
    }

    [Fact]
    public void Buscar_IdentificadorDesconhecido_NaoTrazBanca()
    {
        BancasResolvidasDaConfiguracao bancas = BancasDeUmaBancaDaFase();

        bancas.Buscar(Guid.NewGuid()).Should().BeNull();
    }

    [Fact]
    public void AtuacaoNaBanca_BancaForaDaVersao_NaoTrazAtuacao()
    {
        BancasResolvidasDaConfiguracao bancas = BancasDeUmaBancaDaFase();
        AtuacaoDaPessoaEmBanca lida = new(Guid.NewGuid(), new DateTimeOffset(2026, 3, 1, 0, 0, 0, TimeSpan.Zero), null);

        bancas.AtuacaoNaBanca(lida).Should().BeNull();
    }

    [Fact]
    public void ComComposicaoDeclarada_BancaSemRegraDeDeliberacao_NaoTrazBanca()
    {
        BancaRequerida semRegra = BancaRequerida.Criar(
            ChaveLocal.Criar("homologacao_2").Value!, TiposDeBancaCopiadosDeTeste.De(TipoDeBanca.HomologacaoDasInscricoes), []);

        BancasResolvidasDaConfiguracao bancas = BancasDe(semRegra);

        bancas.Buscar(semRegra.Id).Should().NotBeNull();
        bancas.ComComposicaoDeclarada(semRegra.Id).Should().BeNull();
    }

    private static BancasResolvidasDaConfiguracao BancasDeUmaBancaDaFase() =>
        BancasDe(BancasDeTeste.DaFase(TipoDeBanca.HomologacaoDasInscricoes, ChaveLocal.Criar("homologacao_2").Value!));

    private static BancasResolvidasDaConfiguracao BancasDe(BancaRequerida banca)
    {
        ProcessoSeletivo processo = ProcessoSeletivoConformeBuilder.Criar("PS 2026 — SiSU", [banca], out _);
        return BancasResolvidasDaConfiguracao.Das(ApoioDoFormularioApresentado.EnvelopeDoProcesso(processo, []).Configuracao);
    }
}
