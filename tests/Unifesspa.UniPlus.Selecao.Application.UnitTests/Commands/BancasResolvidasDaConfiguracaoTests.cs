namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Commands.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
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
        EnvelopeReidratado envelope = ApoioDoFormularioApresentado.EnvelopeDoProcesso(processo, []);

        IReadOnlyDictionary<Guid, Banca> bancas = BancasResolvidasDaConfiguracao.Das(envelope.Configuracao);

        bancas.Should().ContainKey(segunda.Id);
        Banca resolvida = bancas[segunda.Id];
        resolvida.FaseId.Should().Be(faseId);
        resolvida.EtapaId.Should().BeNull();
        resolvida.Tipo.Should().Be(TipoDeBanca.HomologacaoDasInscricoes);
        resolvida.Filtro.Declarado.Should().BeFalse();
        bancas.Values.Select(b => b.FaseId).Distinct().Should().Equal(faseId);
    }
}
