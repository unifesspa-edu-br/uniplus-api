namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Services;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ClassificacaoDasInscricoes;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

public sealed class TotaisDoCalculoDtoTests
{
    [Fact(DisplayName = "No cálculo concluído, os totais contam quem tem vaga, quem espera e quem foi eliminado")]
    public void De_Concluida_Conta() =>
        TotaisDoCalculoDto.De(ApoioDoCalculoDaClassificacao.Concluida()).Should().Be(new TotaisDoCalculoDto(
            Inscricoes: 6, ComVaga: 4, EmListaDeEspera: 1, Eliminadas: 1, VagasSemCandidato: 0, VagasSemDecisao: 0, CursosInterrompidosPorEmpate: 0));

    [Fact(DisplayName = "No cálculo interrompido, a lista de espera não existe: vem nula, e não zero")]
    public void De_Interrompida_SemListaDeEspera() =>
        TotaisDoCalculoDto.De(ApoioDoCalculoDaClassificacao.Interrompida()).Should().Be(new TotaisDoCalculoDto(
            Inscricoes: 3, ComVaga: 1, EmListaDeEspera: null, Eliminadas: 0, VagasSemCandidato: 1, VagasSemDecisao: 2, CursosInterrompidosPorEmpate: 1));

    [Fact(DisplayName = "Quem aparece em dois cursos conta uma vez, e só é eliminado quem foi eliminado nos dois")]
    public void De_DoisCursos_ContaPessoas()
    {
        ClassificacaoConcluida umCurso = ApoioDoCalculoDaClassificacao.Concluida();
        ClassificacaoDaOferta curso = umCurso.Ofertas.Single();
        ParticipacaoNaClassificacao eliminada = curso.Participacoes.Single(static participacao => participacao.Nota is null);
        ClassificacaoDaOferta outro = curso with
        {
            Preenchidas = [],
            Participacoes = [.. curso.Participacoes.Select(participacao => participacao with { Nota = eliminada.Nota, Posicao = null })],
        };

        TotaisDoCalculoDto totais = TotaisDoCalculoDto.De(new ClassificacaoConcluida([curso, outro], [.. umCurso.ListasDeEspera, .. umCurso.ListasDeEspera]));

        totais.Should().BeEquivalentTo(new { Inscricoes = 6, ComVaga = 4, EmListaDeEspera = 1, Eliminadas = 1 });
    }
}
