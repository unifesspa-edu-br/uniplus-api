namespace Unifesspa.UniPlus.Ingresso.Application.UnitTests;

using AwesomeAssertions;

using Unifesspa.UniPlus.Ingresso.Application.Services.Chamadas;
using Unifesspa.UniPlus.Ingresso.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Contracts;

using static CenarioDaProposta;

public sealed class ResumoDaPropostaTests
{
    private readonly CenarioDaProposta _cenario = new();
    private readonly ClassificacaoDefinitiva _original = Classificacao();

    [Fact(DisplayName = "O resumo é um SHA-256 em hexadecimal e não depende da ordem em que o resultado chega")]
    public async Task Resumo_MesmoResultadoEmOutraOrdem_Igual()
    {
        string primeiro = await ResumoDeAsync(_original);

        string segundo = await ResumoDeAsync(_original with
        {
            ClassificadosNasVagas = [.. _original.ClassificadosNasVagas.Reverse()],
            Vagas = [.. _original.Vagas.Reverse()],
        });

        primeiro.Should().MatchRegex("^[0-9a-f]{64}$").And.Be(segundo);
    }

    [Fact(DisplayName = "Nota, ordem de classificação, acréscimo e modalidade da vaga não mudam o resumo")]
    public async Task Resumo_DadosQueAPublicacaoNaoGrava_Igual()
    {
        string primeiro = await ResumoDeAsync(_original);

        string segundo = await ResumoDeAsync(ComCadaClassificado(classificado => classificado with
        {
            Desempenho = classificado.Desempenho with { NotaFinal = "500.00", OrdemDeClassificacao = 90, AcrescimoAplicado = true },
            ModalidadeDaVaga = "AC",
        }));

        segundo.Should().Be(primeiro);
    }

    [Theory(DisplayName = "Outro ato, outra inscrição, outro curso, outra modalidade ou outra posição mudam o resumo")]
    [InlineData("ato")]
    [InlineData("inscricao")]
    [InlineData("curso")]
    [InlineData("modalidade")]
    [InlineData("posicao")]
    public async Task Resumo_ListaDiferente_Muda(string mudanca)
    {
        string primeiro = await ResumoDeAsync(_original);

        string segundo = await ResumoDeAsync(Mudada(mudanca));

        segundo.Should().NotBe(primeiro);
    }

    [Fact(DisplayName = "A retificação do edital muda a versão lida e, com ela, o resumo")]
    public async Task Resumo_OutraVersao_Muda()
    {
        string primeiro = await ResumoDeAsync(_original);
        _cenario.Versao = Guid.CreateVersion7();

        string segundo = await ResumoDeAsync(_original);

        segundo.Should().NotBe(primeiro);
    }

    [Fact(DisplayName = "O número da chamada entra no resumo")]
    public async Task Resumo_OutraChamada_Muda()
    {
        PropostaDaChamada proposta = await ProporAsync(_original);

        (proposta with { Numero = 2 }).CalcularResumo().Should().NotBe(proposta.CalcularResumo());
    }

    [Fact(DisplayName = "O tipo da convocação entra no resumo")]
    public async Task Resumo_OutroTipo_Muda()
    {
        PropostaDaChamada proposta = await ProporAsync(_original);
        CursoDaProposta curso = proposta.Cursos[0];
        PropostaDaChamada daReserva = proposta with
        {
            Cursos = [curso with { Convocados = [curso.Convocados[0] with { Tipo = TipoDaConvocacao.CadastroDeReserva }] }, proposta.Cursos[1]],
        };

        daReserva.CalcularResumo().Should().NotBe(proposta.CalcularResumo());
    }

    private ClassificacaoDefinitiva Mudada(string mudanca) => mudanca switch
    {
        "ato" => _original with { AtoId = Guid.CreateVersion7() },
        "inscricao" => ComOPrimeiro(classificado => classificado with { InscricaoId = Guid.CreateVersion7() }),
        "curso" => ComOPrimeiro(classificado => classificado with { OfertaCursoId = Engenharia }),
        "modalidade" => ComOPrimeiro(classificado => classificado with { ModalidadeUtilizada = "AC" }),
        _ => ComOPrimeiro(classificado => classificado with { OrdemDoPreenchimento = 3 }),
    };

    private ClassificacaoDefinitiva ComOPrimeiro(Func<ClassificadoParaAVaga, ClassificadoParaAVaga> mudanca) =>
        _original with
        {
            ClassificadosNasVagas = [mudanca(_original.ClassificadosNasVagas[0]), .. _original.ClassificadosNasVagas.Skip(1)],
        };

    private ClassificacaoDefinitiva ComCadaClassificado(Func<ClassificadoParaAVaga, ClassificadoParaAVaga> mudanca) =>
        _original with { ClassificadosNasVagas = [.. _original.ClassificadosNasVagas.Select(mudanca)] };

    private async Task<string> ResumoDeAsync(ClassificacaoDefinitiva classificacao) =>
        (await ProporAsync(classificacao)).CalcularResumo();

    private async Task<PropostaDaChamada> ProporAsync(ClassificacaoDefinitiva classificacao)
    {
        _cenario.ComResultado(classificacao);
        return (await new MontagemDaProposta(_cenario.Fases, _cenario.Classificacoes).MontarAsync(
            new PedidoDaProposta(Processo, Fase, 1), FaseLida(_cenario.Versao), Agora, CancellationToken.None)).Value!;
    }
}
