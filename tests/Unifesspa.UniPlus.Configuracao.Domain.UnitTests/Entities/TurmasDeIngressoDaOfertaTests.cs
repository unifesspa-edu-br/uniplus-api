namespace Unifesspa.UniPlus.Configuracao.Domain.UnitTests.Entities;

using AwesomeAssertions;

using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;

using static Unifesspa.UniPlus.Configuracao.Domain.UnitTests.Entities.MontagemDaOfertaDeCurso;

public sealed class TurmasDeIngressoDaOfertaTests
{
    [Fact]
    public void Incluir_PeriodoInvalidoESomaExcedida_AcumulaRecusasNaOrdem()
    {
        OfertaCurso oferta = Criar(d => d with { VagasAnuaisAutorizadas = 30 }).Value!;
        oferta.IncluirTurma(Turma(1, 15)).IsSuccess.Should().BeTrue();
        DeclaracaoDaTurmaDeIngresso invalida = Turma(100, 16) with { PeriodoDeIngresso = 5 };

        Result<Guid> resultado = oferta.IncluirTurma(invalida);

        resultado.Errors.Select(e => e.Field).Should().Equal("numero", "periodoDeIngresso", "totalDeVagas");
        resultado.Errors.Select(e => e.Error.Code).Should().Equal(TurmaDeIngressoErrorCodes.NumeroForaDoIntervalo,
            TurmaDeIngressoErrorCodes.PeriodoForaDoCalendario, TurmaDeIngressoErrorCodes.VagasDoAnoAcimaDasAutorizadas);
        oferta.TurmasDeIngresso.Should().HaveCount(1);
    }

    [Fact]
    public void Alterar_TurmaExistente_DesconsideraPropriaTurmaEUsaNovoAno()
    {
        OfertaCurso oferta = Criar(d => d with { VagasAnuaisAutorizadas = 30 }).Value!;
        Guid turma = oferta.IncluirTurma(Turma(1, 30)).Value;

        Result resultado = oferta.AlterarTurma(turma, Turma(1, 30) with { AnoDeIngresso = 2028 });

        resultado.IsSuccess.Should().BeTrue();
        oferta.TurmasDeIngresso.Single().AnoDeIngresso.Should().Be(2028);
    }

    [Fact]
    public void Incluir_NomeComAcentoECaixaDiferentes_RecusaMesmoPeriodo()
    {
        OfertaCurso oferta = Criar().Value!;
        oferta.IncluirTurma(Turma(1, 10) with { Nome = "  Manhã  " }).IsSuccess.Should().BeTrue();

        Result<Guid> resultado = oferta.IncluirTurma(Turma(2, 10) with { Nome = "MANHA" });

        resultado.Error!.Code.Should().Be(TurmaDeIngressoErrorCodes.NomeJaEmUso);
    }

    [Theory]
    [InlineData(null, true)]
    [InlineData(0, false)]
    [InlineData(10, true)]
    [InlineData(9, false)]
    public void Incluir_LimiteAnual_ConfereSoma(int? limite, bool aceita)
    {
        OfertaCurso oferta = Criar(d => d with { VagasAnuaisAutorizadas = limite }).Value!;

        Result<Guid> resultado = oferta.IncluirTurma(Turma(1, 10));

        resultado.IsSuccess.Should().Be(aceita);
    }

    [Fact]
    public void AlterarOferta_LimiteAbaixoDaSoma_RecusaSemMutar()
    {
        OfertaCurso oferta = Criar(d => d with { VagasAnuaisAutorizadas = 30 }).Value!;
        oferta.IncluirTurma(Turma(1, 15)).IsSuccess.Should().BeTrue();
        oferta.IncluirTurma(Turma(2, 15)).IsSuccess.Should().BeTrue();
        DeclaracaoDaOfertaDeCurso declaracao = DeclaracaoComLimite(29);

        Result resultado = oferta.Atualizar(declaracao);

        resultado.Error!.Code.Should().Be(OfertaCursoErrorCodes.VagasAnuaisAbaixoDasTurmas);
        oferta.VagasAnuaisAutorizadas.Should().Be(30);
    }

    [Fact]
    public void ExcluirTurma_LiberaNumeroENome()
    {
        OfertaCurso oferta = Criar().Value!;
        Guid id = oferta.IncluirTurma(Turma(1, 10)).Value;

        oferta.ExcluirTurma(id).IsSuccess.Should().BeTrue();
        oferta.IncluirTurma(Turma(1, 10)).IsSuccess.Should().BeTrue();
    }

    [Fact]
    public void Incluir_DeclaracaoVazia_RecusaTodosOsCamposEmOrdem()
    {
        OfertaCurso oferta = Criar().Value!;
        DeclaracaoDaTurmaDeIngresso vazia = new(null, null, null, null, null, null);

        Result<Guid> resultado = oferta.IncluirTurma(vazia);

        resultado.Errors.Select(e => e.Field).Should().Equal("numero", "nome", "anoDeIngresso", "periodoDeIngresso", "totalDeVagas", "identificadorDoCurriculoNoSistemaAcademico");
        resultado.Errors.Select(e => e.Error.Code).Should().OnlyContain(c => c == CodigosDeValidacao.Obrigatorio);
    }

    [Fact]
    public void Alterar_TurmaInexistente_AcumulaConflitosAntesDaAusencia()
    {
        OfertaCurso oferta = Criar(d => d with { VagasAnuaisAutorizadas = 20 }).Value!;
        oferta.IncluirTurma(Turma(1, 20)).IsSuccess.Should().BeTrue();

        Result resultado = oferta.AlterarTurma(Guid.NewGuid(), Turma(1, 1));

        resultado.Errors.Select(e => e.Error.Code).Should().Equal(
            TurmaDeIngressoErrorCodes.VagasDoAnoAcimaDasAutorizadas,
            TurmaDeIngressoErrorCodes.NumeroJaEmUso, TurmaDeIngressoErrorCodes.NomeJaEmUso, TurmaDeIngressoErrorCodes.NaoEncontrada);
    }

    [Fact]
    public void Incluir_MesmoNomeEmOutroPeriodoEAno_Aceita()
    {
        OfertaCurso oferta = Criar(d => d with { VagasAnuaisAutorizadas = null }).Value!;
        oferta.IncluirTurma(Turma(1, 10)).IsSuccess.Should().BeTrue();

        oferta.IncluirTurma(Turma(2, 10) with { Nome = "Turma 1", PeriodoDeIngresso = 4 }).IsSuccess.Should().BeTrue();
        oferta.IncluirTurma(Turma(1, 10) with { AnoDeIngresso = 2028 }).IsSuccess.Should().BeTrue();
    }

    [Fact]
    public void Incluir_NomeFormadoPorMarcaDeAcentuacao_AceitaNomeInformado()
    {
        OfertaCurso oferta = Criar().Value!;

        Result<Guid> resultado = oferta.IncluirTurma(Turma(1, 10) with { Nome = "\u0301" });

        resultado.IsSuccess.Should().BeTrue();
        oferta.TurmasDeIngresso.Single().NomeParaComparacao.Should().BeEmpty();
    }

    [Fact]
    public void Alterar_NumeroENomeJaUsados_RecusaSemModificarTurma()
    {
        OfertaCurso oferta = Criar().Value!;
        oferta.IncluirTurma(Turma(1, 10));
        Guid id = oferta.IncluirTurma(Turma(2, 10)).Value;

        Result resultado = oferta.AlterarTurma(id, Turma(1, 10));

        resultado.Errors.Select(e => e.Error.Code).Should().Equal(TurmaDeIngressoErrorCodes.NumeroJaEmUso, TurmaDeIngressoErrorCodes.NomeJaEmUso);
        oferta.TurmasDeIngresso.Single(t => t.Id == id).Numero.Should().Be(2);
    }

    private static DeclaracaoDaOfertaDeCurso DeclaracaoComLimite(int? limite) => new(
        "ENF_BACHARELADO_MARABA", "REGULAR", "PRESENCIAL", "EXTENSIVO", "REGULAR", ["MATUTINO"],
        "123456", "ENG-01", limite, null, "Portaria MEC 123/2020");

    private static DeclaracaoDaTurmaDeIngresso Turma(int numero, int vagas) =>
        new(numero, $"Turma {numero}", 2027, 2, vagas, "curriculo");
}
