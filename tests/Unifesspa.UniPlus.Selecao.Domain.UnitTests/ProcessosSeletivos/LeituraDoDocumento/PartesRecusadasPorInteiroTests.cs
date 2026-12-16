namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Etapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using Xunit;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento.DocumentoLidoDeTeste;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento.EtapasLidasDeTeste;

public sealed class PartesRecusadasPorInteiroTests
{
    [Fact]
    public void Cronograma_FaseDeTipoInexistenteNaTerceiraPosicao_CitaPosicaoDoDocumento()
    {
        IdentificacaoECronogramaLidos lidos = Ler(Documento(Fase(0, "a"), Fase(1, "b"), Fase(2, "c", "INEXISTENTE")));
        CronogramaDoProcesso cronograma = Cronograma(lidos);

        cronograma.FasesRecusadasPelaLeitura.Should().Equal(FaseOuEtapaCitada.FaseRecusadaPorInteira(3));
        cronograma.TemParteRecusadaNaListaDeFases.Should().BeTrue();
    }

    [Fact]
    public void Etapas_EtapaDeTipoInexistenteNaTerceiraPosicao_CitaPosicaoDoDocumento()
    {
        EtapasLidas lidas = Ler(Etapa(0, "a"), Etapa(1, "b"), SemNome(Etapa(2, "c", tipo: "INEXISTENTE")));
        EtapasDoProcesso etapas = EtapasDoProcesso.Das(lidas.Etapas, Origem(lidas));

        etapas.EtapasRecusadasPelaLeitura.Should().Equal(FaseOuEtapaCitada.EtapaRecusadaPorInteira(3));
        etapas.LeituraRecusouEtapa.Should().BeTrue();
    }

    [Fact]
    public void Cronograma_DuasFasesRecusadasComVariasCausas_CitaCadaPosicaoUmaVez()
    {
        IdentificacaoECronogramaLidos lidos = Ler(Documento(
            Fase(0, "a", "INEXISTENTE", "INEXISTENTE"), Fase(1, "b"), Fase(2, "c", "INEXISTENTE")));

        lidos.Origem.PartesRecusadas.Count(parte => parte.PosicaoDeOrigem == 0).Should().BeGreaterThan(1);
        Cronograma(lidos).FasesRecusadasPelaLeitura.Should().Equal(
            FaseOuEtapaCitada.FaseRecusadaPorInteira(1), FaseOuEtapaCitada.FaseRecusadaPorInteira(3));
    }

    [Fact]
    public void Etapas_DuasEtapasRecusadasComVariasCausas_CitaCadaPosicaoUmaVez()
    {
        EtapasLidas lidas = Ler(SemNome(Etapa(0, "a", tipo: "INEXISTENTE", fase: "ausente")), Etapa(1, "b"), SemNome(Etapa(2, "c", tipo: "INEXISTENTE")));
        OrigemNoDocumento origem = Origem(lidas);

        origem.PartesRecusadas.Count(parte => parte.PosicaoDeOrigem == 0).Should().BeGreaterThan(1);
        EtapasDoProcesso.Das(lidas.Etapas, origem).EtapasRecusadasPelaLeitura.Should().Equal(
            FaseOuEtapaCitada.EtapaRecusadaPorInteira(1), FaseOuEtapaCitada.EtapaRecusadaPorInteira(3));
    }

    [Fact]
    public void Etapas_OrigemComFaseRecusada_RecebeMesmasCitacoesDoCronograma()
    {
        IdentificacaoECronogramaLidos lidos = Ler(Documento(Fase(0, "a"), Fase(1, "b"), Fase(2, "c", "INEXISTENTE")));
        EtapasDoProcesso etapas = EtapasDoProcesso.Das([], lidos.Origem);

        etapas.FasesRecusadasPelaLeitura.Should().Equal(Cronograma(lidos).FasesRecusadasPelaLeitura);
        etapas.TemParteRecusadaNaListaDeFases.Should().BeTrue();
    }

    [Fact]
    public void Processo_SemRecusas_DevolveListasVazias()
    {
        CronogramaDoProcesso cronograma = Cronograma(Ler(Documento(Fase(0, "a"))));
        EtapasLidas lidas = Ler(Etapa(0, "a"));
        EtapasDoProcesso etapas = EtapasDoProcesso.Das(lidas.Etapas, Origem(lidas));

        cronograma.FasesRecusadasPelaLeitura.Should().BeEmpty();
        etapas.FasesRecusadasPelaLeitura.Should().BeEmpty();
        etapas.EtapasRecusadasPelaLeitura.Should().BeEmpty();
        cronograma.TemParteRecusadaNaListaDeFases.Should().BeFalse();
        etapas.LeituraRecusouEtapa.Should().BeFalse();
    }

    [Fact]
    public void Processo_ListaInteiraRecusadaSemPosicao_CitaAsListasERefleteNosIndicadores()
    {
        FieldError causa = new("lista", new DomainError("erro", "Lista recusada."));
        OrigemNoDocumento origem = OrigemNoDocumento.SoComPartesRecusadas([new("fases", null, null, causa), new("etapas", null, null, causa)]);
        CronogramaDoProcesso cronograma = CronogramaDoProcesso.Do([], origem);
        EtapasDoProcesso etapas = EtapasDoProcesso.Das([], origem);

        cronograma.TemParteRecusadaNaListaDeFases.Should().BeTrue();
        etapas.TemParteRecusadaNaListaDeFases.Should().BeTrue();
        etapas.LeituraRecusouEtapa.Should().BeTrue();
        cronograma.FasesRecusadasPelaLeitura.Should().Equal(FaseOuEtapaCitada.ListaDeFasesRecusada());
        etapas.FasesRecusadasPelaLeitura.Should().Equal(FaseOuEtapaCitada.ListaDeFasesRecusada());
        etapas.EtapasRecusadasPelaLeitura.Should().Equal(FaseOuEtapaCitada.ListaDeEtapasRecusada());
    }

    [Fact]
    public void Etapas_EtapaRecusadaComNome_CitaNome()
    {
        EtapasLidas lidas = Ler(Etapa(0, "a", tipo: "INEXISTENTE"));
        EtapasDoProcesso etapas = EtapasDoProcesso.Das(lidas.Etapas, Origem(lidas));

        FaseOuEtapaCitada.ComParteRecusada("Pendente", etapas.EtapasRecusadasPelaLeitura).Should()
            .Be("Pendente (etapas com declaração recusada: \"Prova objetiva de exemplo\")");
    }

    [Fact]
    public void Cronograma_FaseRecusadaComNomeDisponivel_CitaNome()
    {
        FieldError causa = new("tipo", new DomainError("erro", "Tipo recusado."));
        ParteRecusada parte = new("fases", null, 0, causa) { NomeInformado = "Fase de exemplo" };
        OrigemNoDocumento origem = OrigemNoDocumento.SoComPartesRecusadas([parte]);

        FaseOuEtapaCitada.ComParteRecusada("Pendente", CronogramaDoProcesso.Do([], origem).FasesRecusadasPelaLeitura).Should()
            .Be("Pendente (fases com declaração recusada: \"Fase de exemplo\")");
    }

    private static EtapaNoDocumento SemNome(EtapaNoDocumento etapa) =>
        etapa with { Identificacao = etapa.Identificacao with { Nome = null } };
}
