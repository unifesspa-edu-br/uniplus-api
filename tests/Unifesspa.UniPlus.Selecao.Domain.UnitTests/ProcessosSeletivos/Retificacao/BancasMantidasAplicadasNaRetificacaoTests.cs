namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Retificacao;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities.ApoioDaPublicacaoDoProcessoSeletivo;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities.ApoioDaRetificacaoDoProcessoSeletivo;

public sealed class BancasMantidasAplicadasNaRetificacaoTests
{
    [Fact]
    public void AplicarDocumentoDaRetificacao_RegrasDeFaseEEtapa_SubstituiAsRegras()
    {
        (ProcessoSeletivo processo, BancaRequerida fase, BancaDaEtapa etapa) = ProcessoComBancas();
        RegraDeDeliberacao regraDaFase = BancasDeTeste.Regra(5, 4);
        RegraDeDeliberacao regraDaEtapa = BancasDeTeste.Regra(7, 4);
        Aplicar(processo, Bancas(processo, regraDaFase, regraDaEtapa));
        fase.RegraDeDeliberacao.Should().BeSameAs(regraDaFase);
        etapa.RegraDeDeliberacao.Should().BeSameAs(regraDaEtapa);
    }

    [Fact]
    public void AplicarDocumentoDaRetificacao_RegrasNulas_RemoveAsRegras()
    {
        (ProcessoSeletivo processo, BancaRequerida fase, BancaDaEtapa etapa) = ProcessoComBancas();
        Aplicar(processo, Bancas(processo, null, null));
        fase.RegraDeDeliberacao.Should().BeNull();
        etapa.RegraDeDeliberacao.Should().BeNull();
    }

    [Fact]
    public void AplicarDocumentoDaRetificacao_BancasNaoCitadasOuInexistentes_PreservaAsExistentes()
    {
        (ProcessoSeletivo processo, BancaRequerida fase, BancaDaEtapa etapa) = ProcessoComBancas();
        RegraDeDeliberacao? regraDaFase = fase.RegraDeDeliberacao;
        RegraDeDeliberacao? regraDaEtapa = etapa.RegraDeDeliberacao;
        BancasMantidasLidas bancas = new(
            new Dictionary<string, IReadOnlyList<RegraLidaDaBanca>> { [processo.CronogramaFases[0].Chave.Valor] = [new(Chave("ausente"), null)] },
            new Dictionary<string, IReadOnlyList<RegraLidaDaBanca>> { [processo.Etapas[0].Chave.Valor] = [new(Chave("ausente"), null)] }, OrigemNoDocumento.Identidade);
        Aplicar(processo, bancas);
        fase.RegraDeDeliberacao.Should().BeSameAs(regraDaFase);
        etapa.RegraDeDeliberacao.Should().BeSameAs(regraDaEtapa);
    }

    [Fact]
    public void AplicarDocumentoDaRetificacao_SemBancasMantidas_PreservaAsRegras()
    {
        (ProcessoSeletivo processo, BancaRequerida fase, BancaDaEtapa etapa) = ProcessoComBancas();
        RegraDeDeliberacao? regraDaFase = fase.RegraDeDeliberacao;
        RegraDeDeliberacao? regraDaEtapa = etapa.RegraDeDeliberacao;
        Aplicar(processo, null);
        fase.RegraDeDeliberacao.Should().BeSameAs(regraDaFase);
        etapa.RegraDeDeliberacao.Should().BeSameAs(regraDaEtapa);
    }

    private static (ProcessoSeletivo, BancaRequerida, BancaDaEtapa) ProcessoComBancas()
    {
        ProcessoSeletivo processo = NovoProcessoPublicado(Relogio(), out _);
        BancaRequerida fase = BancaRequerida.Criar(Chave("fase"), TiposDeBancaCopiadosDeTeste.De(TipoDeBanca.AnaliseDocumental), [], BancasDeTeste.Regra());
        BancaDaEtapa etapa = BancaDaEtapa.Criar(Chave("etapa"), TiposDeBancaCopiadosDeTeste.De(TipoDeBanca.Entrevista), BancasDeTeste.Regra());
        processo.CronogramaFases[0].IncluirBancas([fase]);
        processo.Etapas[0].DefinirBancas([etapa]);
        return (processo, fase, etapa);
    }

    private static BancasMantidasLidas Bancas(ProcessoSeletivo processo, RegraDeDeliberacao? fase, RegraDeDeliberacao? etapa) => new(
        new Dictionary<string, IReadOnlyList<RegraLidaDaBanca>> { [processo.CronogramaFases[0].Chave.Valor] = [new(Chave("fase"), fase)] },
        new Dictionary<string, IReadOnlyList<RegraLidaDaBanca>> { [processo.Etapas[0].Chave.Valor] = [new(Chave("etapa"), etapa)] }, OrigemNoDocumento.Identidade);

    private static ChaveLocal Chave(string valor) => ChaveLocal.Criar(valor).Value;

    private static void Aplicar(ProcessoSeletivo processo, BancasMantidasLidas? bancas) =>
        processo.AplicarDocumentoDaRetificacao(new(new([], []), null) { BancasMantidas = bancas }).IsSuccess.Should().BeTrue();
}
