namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;

using AwesomeAssertions;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ClassificacaoDasInscricoes;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ListaDeEspera;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Readers;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ApuracaoDaHomologacao;

[Trait("Category", "Integration")]
public sealed class LeitorDasPessoasDoCursoTests(ProcessoSeletivoDbFixture fixture) : IClassFixture<ProcessoSeletivoDbFixture>
{
    [Fact(DisplayName = "A lista traz todas as pessoas do curso, com a posição, a vaga remanejada, as colocações e quem foi eliminado")]
    public async Task Listar_PrimeiroCurso_TodasAsPessoas()
    {
        Cenario cenario = await GravarAsync(ComDuasOpcoes, ResultadosDaClassificacaoDeTeste.InscricoesDaConcluida);

        IReadOnlyList<PessoaDoCurso> pessoas = await ListarAsync(cenario, curso: 0);

        pessoas.OrderBy(static pessoa => pessoa.Posicao ?? int.MaxValue).Select(Resumo).Should().Equal(
            (cenario.Inscricoes[0], 1, 1, "AC", false, new VagaDaPessoaNoCurso("AC", "AC"), ""),
            (cenario.Inscricoes[1], 1, 2, "AC LI_EP", false, new VagaDaPessoaNoCurso("AC", "AC"), ""),
            (cenario.Inscricoes[2], 1, 3, "AC LI_EP", false, new VagaDaPessoaNoCurso("LI_EP", "LI_EP"), ""),
            (cenario.Inscricoes[3], 1, 4, "AC LI_EP", false, new VagaDaPessoaNoCurso("LB_Q", "LI_EP"), ""),
            (cenario.Inscricoes[4], 1, 5, "AC LI_EP", false, null, "AC:1 LI_EP:1"),
            (cenario.Inscricoes[5], 1, null, "AC", true, null, ""));
        pessoas.Should().OnlyContain(static pessoa => !pessoa.EmDisputaPelaUltimaVaga && !pessoa.TemVagaEmOutroCurso);
        pessoas.Select(static pessoa => (pessoa.InscricaoId, pessoa.NumeroInscricao)).Should().BeEquivalentTo(cenario.Numeros);
    }

    [Fact(DisplayName = "Com uma inscrição informada, só ela vem, igual à da lista inteira; a que não está no curso não vem")]
    public async Task Listar_UmaInscricao_SoEla()
    {
        Cenario cenario = await GravarAsync(ComDuasOpcoes, ResultadosDaClassificacaoDeTeste.InscricoesDaConcluida);
        PessoaDoCurso naLista = (await ListarAsync(cenario, curso: 0)).Single(pessoa => pessoa.InscricaoId == cenario.Inscricoes[4]);

        foreach ((Guid pedida, PessoaDoCurso[] esperadas) in new[] { (cenario.Inscricoes[4], new[] { naLista }), (Guid.CreateVersion7(), []) })
        {
            (await NoLeitorAsync(leitor => leitor.ListarAsync(cenario.ProcessoId, cenario.Calculo.Id, cenario.Curso(0), pedida)))
                .Lido.Should().BeEquivalentTo(esperadas);
        }
    }

    [Fact(DisplayName = "No outro curso, a lista diz quem já tem vaga no primeiro e não traz a vaga nem as colocações de lá")]
    public async Task Listar_SegundoCurso_VagaEmOutroCurso()
    {
        Cenario cenario = await GravarAsync(ComDuasOpcoes, ResultadosDaClassificacaoDeTeste.InscricoesDaConcluida);

        IReadOnlyList<PessoaDoCurso> pessoas = await ListarAsync(cenario, curso: 1);

        pessoas.Should().HaveCount(6).And.OnlyContain(static pessoa => pessoa.NumeroDaOpcao == 2 && pessoa.Vaga == null && pessoa.Colocacoes.Count == 0);
        pessoas.Where(static pessoa => pessoa.TemVagaEmOutroCurso).Select(static pessoa => pessoa.InscricaoId).Should().BeEquivalentTo(cenario.Inscricoes[..4]);
    }

    [Fact(DisplayName = "No cálculo que parou por empate, a lista diz quem disputa a última vaga")]
    public async Task Listar_CalculoInterrompido_QuemDisputa()
    {
        Cenario cenario = await GravarAsync(ResultadosDaClassificacaoDeTeste.Interrompida, ResultadosDaClassificacaoDeTeste.InscricoesDaInterrompida);

        IReadOnlyList<PessoaDoCurso> emDisputa = await ListarAsync(cenario, curso: 0);
        PessoaDoCurso comVaga = (await ListarAsync(cenario, curso: 1)).Should().ContainSingle().Which;

        emDisputa.Select(static pessoa => pessoa.InscricaoId).Should().BeEquivalentTo(cenario.Inscricoes[..2]);
        emDisputa.Should().OnlyContain(static pessoa => pessoa.EmDisputaPelaUltimaVaga && pessoa.Vaga == null && pessoa.Colocacoes.Count == 0);
        (comVaga.InscricaoId, comVaga.EmDisputaPelaUltimaVaga, comVaga.Vaga).Should().Be((cenario.Inscricoes[2], false, new VagaDaPessoaNoCurso("AC", "AC")));
    }

    [Fact(DisplayName = "O cálculo de outro processo e o curso que não é do cálculo não são lidos")]
    public async Task Ler_ForaDoCalculo_NaoLe()
    {
        Cenario cenario = await GravarAsync(ComDuasOpcoes, ResultadosDaClassificacaoDeTeste.InscricoesDaConcluida);

        foreach ((Guid processo, Guid calculo, Guid curso) in new[]
        {
            (Guid.CreateVersion7(), cenario.Calculo.Id, cenario.Curso(0)),
            (cenario.ProcessoId, Guid.CreateVersion7(), cenario.Curso(0)),
            (cenario.ProcessoId, cenario.Calculo.Id, Guid.CreateVersion7()),
        })
        {
            (await NoLeitorAsync(leitor => leitor.ListarAsync(processo, calculo, curso))).Lido.Should().BeNull();
            (await NoLeitorAsync(leitor => leitor.LerNoCursoAsync(processo, calculo, curso, cenario.Inscricoes))).Lido.Should().BeEmpty();
        }
    }

    [Fact(DisplayName = "A leitura das inscrições pedidas traz as notas, as edições e as eliminações delas no curso, sem a vaga e as colocações, e nada do outro curso nem das outras pessoas")]
    public async Task LerNoCurso_InscricoesPedidas_TudoDoCurso()
    {
        Cenario cenario = await GravarAsync(ComDuasOpcoes, ResultadosDaClassificacaoDeTeste.InscricoesDaConcluida);
        Guid[] pedidas = [cenario.Inscricoes[1], cenario.Inscricoes[3], cenario.Inscricoes[4], cenario.Inscricoes[5]];

        IReadOnlyList<ParticipacaoNoCalculo> lidas =
            (await NoLeitorAsync(leitor => leitor.LerNoCursoAsync(cenario.ProcessoId, cenario.Calculo.Id, cenario.Curso(0), pedidas))).Lido;

        lidas.Should().BeEquivalentTo(cenario.Oferta(0).Participacoes.Where(participacao => pedidas.Contains(participacao.InscricaoId)),
            static opcoes => opcoes.Excluding(static participacao => participacao.Vaga).Excluding(static participacao => participacao.Colocacoes)).And.HaveCount(4);
        lidas.Should().OnlyContain(static participacao => participacao.Vaga == null && participacao.Colocacoes.Count == 0);
        lidas.SelectMany(static participacao => participacao.Edicoes).SelectMany(static edicao => edicao.Eliminacoes).Should().HaveCount(4);
    }

    [Fact(DisplayName = "O número de consultas não depende de quantas pessoas são lidas")]
    public async Task Ler_MaisPessoas_MesmoNumeroDeConsultas()
    {
        Cenario cenario = await GravarAsync(ComDuasOpcoes, ResultadosDaClassificacaoDeTeste.InscricoesDaConcluida);

        (await NoLeitorAsync(leitor => leitor.ListarAsync(cenario.ProcessoId, cenario.Calculo.Id, cenario.Curso(0)))).Consultas.Should().Be(3);
        foreach (int quantidade in new[] { 1, 6 })
        {
            (await NoLeitorAsync(leitor => leitor.LerNoCursoAsync(
                cenario.ProcessoId, cenario.Calculo.Id, cenario.Curso(0), cenario.Inscricoes[..quantidade]))).Consultas.Should().Be(3);
        }
    }

    // As mesmas pessoas no segundo curso, em que ninguém tem vaga nem espera por ela.
    private static ClassificacaoConcluida ComDuasOpcoes(Guid[] inscricoes)
    {
        ClassificacaoConcluida primeira = ResultadosDaClassificacaoDeTeste.Concluida(inscricoes);
        ClassificacaoDaOferta segunda = primeira.Ofertas.Single() with
        {
            OfertaCursoOrigemId = Guid.CreateVersion7(),
            Participacoes = [.. primeira.Ofertas.Single().Participacoes.Select(static participacao => participacao with { NumeroDaOpcao = 2, Modalidades = ["AC"] })],
            Vagas = [new("AC", 1, 0, 1, 0, 0, null)],
            Preenchidas = [],
        };
        return new([.. primeira.Ofertas, segunda], [.. primeira.ListasDeEspera, new ListaDeEsperaMontada(segunda.OfertaCursoOrigemId, [])]);
    }

    private static (Guid Inscricao, int Opcao, int? Posicao, string Modalidades, bool Eliminada, VagaDaPessoaNoCurso? Vaga, string Colocacoes) Resumo(PessoaDoCurso pessoa) =>
        (pessoa.InscricaoId, pessoa.NumeroDaOpcao, pessoa.Posicao, string.Join(' ', pessoa.Modalidades), pessoa.Eliminada, pessoa.Vaga, Colocacoes(pessoa));

    private static string Colocacoes(PessoaDoCurso pessoa) => string.Join(' ', pessoa.Colocacoes
        .OrderBy(static item => item.Modalidade, StringComparer.Ordinal).Select(static item => $"{item.Modalidade}:{item.Colocacao}"));

    private async Task<Cenario> GravarAsync(Func<Guid[], ClassificacaoCalculada> resultado, int quantidade)
    {
        CenarioDoCalculoDaClassificacao cenario = await CenarioDoCalculoDaClassificacao.CriarAsync(fixture);
        await using UniPlusDbContext contexto = fixture.CreateDbContext();
        Guid[] inscricoes = await cenario.InscreverAsync(contexto, quantidade);
        CalculoDaClassificacao calculo = await cenario.GravarAsync(contexto, resultado(inscricoes));
        return new(cenario.ProcessoId, calculo, inscricoes,
            [.. contexto.Inscricoes.Local.Select(static inscricao => (inscricao.Id, inscricao.NumeroInscricao))]);
    }

    private async Task<IReadOnlyList<PessoaDoCurso>> ListarAsync(Cenario cenario, int curso) =>
        (await NoLeitorAsync(leitor => leitor.ListarAsync(cenario.ProcessoId, cenario.Calculo.Id, cenario.Curso(curso)))).Lido!;

    private async Task<(T Lido, int Consultas)> NoLeitorAsync<T>(Func<LeitorDasPessoasDoCurso, Task<T>> ler)
    {
        await using UniPlusDbContext contexto = fixture.CreateDbContext();
        using ContadorDeComandosDaConsulta contador = new(contexto.ContextId.InstanceId);
        return (await ler(new(contexto)), contador.Quantidade);
    }

    private sealed record Cenario(Guid ProcessoId, CalculoDaClassificacao Calculo, Guid[] Inscricoes, (Guid Id, string? Numero)[] Numeros)
    {
        // A ordem é a do resultado registrado: 0 é o curso da 1ª opção, e 1, o da 2ª.
        internal OfertaDoCalculo Oferta(int ordem) => Calculo.Ofertas.ElementAt(ordem);

        internal Guid Curso(int ordem) => Oferta(ordem).OfertaCursoOrigemId;
    }
}
