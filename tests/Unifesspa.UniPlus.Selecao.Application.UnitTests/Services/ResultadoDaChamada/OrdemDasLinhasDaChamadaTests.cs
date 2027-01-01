namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.ResultadoDaChamada;

using System.Globalization;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Ingresso.Contracts;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Services.ResultadoDaChamada;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class OrdemDasLinhasDaChamadaTests
{
    [Fact]
    public async Task Montar_CursosEInscricoesForaDeOrdem_SegueAVersaoEONumero()
    {
        CenarioDasPessoasDoResultado cenario = new();
        FaseCronograma fase = CenarioDoResultadoDaChamada.FaseDeHabilitacao();
        Guid primeiroCurso = Guid.CreateVersion7();
        Guid segundoCurso = Guid.CreateVersion7();
        ChamadaPublicadaView chamada = cenario.Chamadas.ChamarComOfertas(fase, (primeiroCurso, "Primeiro"), (segundoCurso, "Segundo"));
        ConvocacaoView[] convocados = cenario.Chamadas.ConvocarNosCursos(chamada, segundoCurso, primeiroCurso, primeiroCurso);

        IReadOnlyList<LinhaDaListaDaChamada> linhas = await MontarAsync(cenario, fase, chamada, convocados);

        linhas.Select(static linha => linha.NumeroDaInscricao).Should().Equal("1", "2", "3");
        linhas.Select(static linha => linha.Curso.CursoNome).Should().Equal("Primeiro", "Primeiro", "Segundo");
    }

    [Fact]
    public async Task Montar_CursosComMesmoNome_SeparaPelaOferta()
    {
        CenarioDasPessoasDoResultado cenario = new();
        FaseCronograma fase = CenarioDoResultadoDaChamada.FaseDeHabilitacao();
        Guid primeira = Guid.Parse("11111111-1111-7111-8111-111111111111");
        Guid segunda = Guid.Parse("22222222-2222-7222-8222-222222222222");
        ChamadaPublicadaView chamada = cenario.Chamadas.ChamarComOfertas(fase, (primeira, "Física"), (segunda, "Física"));
        ConvocacaoView[] convocados = cenario.Chamadas.ConvocarNosCursos(chamada, primeira, segunda, primeira);

        IReadOnlyList<LinhaDaListaDaChamada> linhas = await MontarAsync(cenario, fase, chamada, convocados);

        linhas.Select(static linha => linha.OfertaCursoOrigemId).Should().Equal(primeira, primeira, segunda);
        linhas.Should().OnlyContain(static linha => linha.Curso.CursoNome == "Física");
        linhas.Select(static linha => linha.Curso.Codigo).Distinct().Should().HaveCount(2);
        linhas.Should().OnlyContain(static linha => linha.Curso.Turnos.Count > 0 && linha.Curso.CidadeDoLocalDeOferta.Length > 0);
    }

    [Fact]
    public async Task Montar_SemBancaComSemEnvio_IncluiAnaliseDocumentalIndeferida()
    {
        CenarioDasPessoasDoResultado cenario = new();
        FaseCronograma fase = CenarioDoResultadoDaChamada.FaseDeHabilitacao();
        Guid curso = Guid.CreateVersion7();
        ChamadaPublicadaView chamada = cenario.Chamadas.ChamarComOfertas(fase, (curso, "Física"));
        ConvocacaoView[] convocados = cenario.Chamadas.ConvocarNosCursos(chamada, curso);

        IReadOnlyList<LinhaDaListaDaChamada> linhas = await MontarAsync(cenario, fase, chamada, convocados);

        AnaliseNaLista analise = linhas.Single().Analises.Should().ContainSingle().Subject;
        analise.Banca.Should().Be(TipoDeBanca.AnaliseDocumental);
        analise.Situacao.Should().Be(SituacaoDaAnaliseNaLista.Indeferida);
        analise.Motivos.Should().ContainSingle().Which.Descricao.Should().Be(OrigemDoResultadoDaAvaliacao.SemEnvio.Rotulo());
    }

    [Fact]
    public async Task Montar_SemEnvioComDoisMotivos_RetornaTodosSemItens()
    {
        CenarioDasPessoasDoResultado cenario = new();
        FaseCronograma fase = CenarioDoResultadoDaChamada.FaseComBancas(BancasDeTeste.DaFase(TipoDeBanca.AnaliseDocumental));
        Guid curso = Guid.CreateVersion7();
        ChamadaPublicadaView chamada = cenario.Chamadas.ChamarComOfertas(fase, (curso, "Física"));
        ConvocacaoView[] convocados = cenario.Chamadas.ConvocarNosCursos(chamada, curso);
        LugarDaDecisao lugar = LugarDaDecisao.DaFase(fase.TipoFaseOrigemId);
        cenario.Escolher(lugar, Motivo("Z", "Motivo Z"));
        cenario.Escolher(lugar, Motivo("A", "Motivo A"));

        IReadOnlyList<LinhaDaListaDaChamada> linhas = await MontarAsync(cenario, fase, chamada, convocados);

        AnaliseNaLista analise = linhas.Single().Analises.Single(static item => item.Banca == TipoDeBanca.AnaliseDocumental);
        analise.Motivos.Select(static motivo => motivo.Descricao).Should().Equal("Motivo A", "Motivo Z");
        analise.Motivos.Should().OnlyContain(static motivo => motivo.ItensDoEdital.Count == 0);
    }

    private static async Task<IReadOnlyList<LinhaDaListaDaChamada>> MontarAsync(
        CenarioDasPessoasDoResultado cenario, FaseCronograma fase, ChamadaPublicadaView chamada, ConvocacaoView[] convocados)
    {
        Result<ChamadaLocalizada> localizada = await cenario.Chamadas.Localizacao().LocalizarAsync(
            cenario.Chamadas.ProcessoId, fase.Id, chamada.ChamadaId, fase.Produtos.Single().Id, cenario.Chamadas.Agora, CancellationToken.None);
        IInscricaoRepository inscricoes = Substitute.For<IInscricaoRepository>();
        ResumoDaInscricaoDoProcesso[] resumos = [.. convocados.Select((convocado, indice) => Resumo(convocado, (convocados.Length - indice).ToString(CultureInfo.InvariantCulture)))];
        inscricoes.ObterResumosAsync(Arg.Any<Guid>(), Arg.Any<IReadOnlyList<Guid>>(), Arg.Any<DadosPessoaisLidosNaListagem>(), Arg.Any<CancellationToken>())
            .Returns(resumos);
        LinhasDaListaDaChamada servico = new(inscricoes, cenario.Participacao(), cenario.LeituraDosPareceres());
        Result<IReadOnlyList<LinhaDaListaDaChamada>> linhas = await servico.MontarAsync(localizada.Value!, CancellationToken.None);
        return linhas.Value!;
    }

    private static ResumoDaInscricaoDoProcesso Resumo(ConvocacaoView convocado, string numero) =>
        new(convocado.InscricaoId, numero, SituacaoInscricao.Enviada, Guid.NewGuid(), null, null, null, null, null);

    private static MotivoDeDecisao Motivo(string codigo, string descricao) => MotivoDeDecisao.Criar(new CamposDoMotivo(
        TipoMotivoDeDecisao.AnaliseDocumental.Codigo(), codigo, descricao, SubclassificacaoDaAnaliseDocumental.SemEnvio.Codigo(),
        SentidoDoMotivo.Desfavoravel)).Value!;
}
