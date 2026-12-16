namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Retificacao;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class ConferenciaDosFormulariosDeFaseConcluidaTests
{
    private static readonly DateTimeOffset Instante = new(2027, 3, 10, 12, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData(TipoDaAlteracao.ParteIncluida, null, "/formularios/0", true)]
    [InlineData(TipoDaAlteracao.ParteRetirada, null, "/formularios", true)]
    [InlineData(TipoDaAlteracao.CampoAlterado, "obrigatorio", "/formularios/0/obrigatorio", true)]
    [InlineData(TipoDaAlteracao.CampoAlterado, "faseChave", "/formularios/0/faseChave", true)]
    [InlineData(TipoDaAlteracao.CampoAlterado, "permiteEnviarComOCadastroEmAnalise", "/formularios/0/permiteEnviarComOCadastroEmAnalise", true)]
    [InlineData(TipoDaAlteracao.ParteIncluida, null, "/formularios/0", false)]
    [InlineData(TipoDaAlteracao.ParteRetirada, null, "/formularios", false)]
    [InlineData(TipoDaAlteracao.CampoAlterado, "obrigatorio", "/formularios/0/obrigatorio", false)]
    public void Conferir_AlteracaoProtegida_ConfereFase(TipoDaAlteracao tipo, string? campo, string ponteiro, bool concluida)
    {
        FaseCronograma fase = Fase(concluida);
        DadosDaExecucao dados = new() { Instante = Instante, FasesIniciadas = new([new(fase.TipoFaseOrigemId, fase.UnidadeResponsavel?.OrigemId)]), ItensPublicados = new HashSet<IdentidadeDoItemDoEdital>() };
        AlteracoesDoDocumento alteracoes = new([new("/formularios", "BASE", campo, ponteiro, tipo)]);
        FormularioDeclarado daBase = new(CodigoDoFormulario.Criar("BASE").Value!, fase.Id, true);
        IReadOnlyList<FieldError> causas = ConferenciaDosFormulariosDeFaseConcluida.Conferir(alteracoes,
            [new FormularioNoDocumento(0, "BASE", "inscricao")], [daBase], new AndamentoDasFases([fase], [], dados));
        causas.Should().HaveCount(concluida ? 1 : 0);
        if (concluida) causas[0].Field.Should().Be(ponteiro);
    }

    [Theory]
    [InlineData(true, false, 1)]
    [InlineData(false, true, 1)]
    [InlineData(true, true, 1)]
    [InlineData(false, false, 0)]
    public void Conferir_MudancaDeFase_ProtegeOrigemEDestino(bool origemConcluida, bool destinoConcluido, int quantidade)
    {
        FaseCronograma origem = Fase(origemConcluida);
        FaseCronograma destino = OutraFase(destinoConcluido);
        DadosDaExecucao dados = new() { Instante = Instante, FasesIniciadas = new([new(origem.TipoFaseOrigemId, origem.UnidadeResponsavel?.OrigemId), new(destino.TipoFaseOrigemId, destino.UnidadeResponsavel?.OrigemId)]), ItensPublicados = new HashSet<IdentidadeDoItemDoEdital>() };
        AlteracoesDoDocumento alteracoes = new([new("/formularios", "BASE", "faseChave", "/formularios/0/faseChave", TipoDaAlteracao.CampoAlterado)]);
        FormularioDeclarado daBase = new(CodigoDoFormulario.Criar("BASE").Value!, origem.Id, true);
        IReadOnlyList<FieldError> causas = ConferenciaDosFormulariosDeFaseConcluida.Conferir(alteracoes,
            [new FormularioNoDocumento(0, "BASE", "destino")], [daBase], new AndamentoDasFases([origem, destino], [], dados));
        if (quantidade == 0) causas.Should().BeEmpty();
        else causas.Select(static c => (c.Field, c.Error.Code)).Should().Equal(
            ("/formularios/0/faseChave", RetificacaoErrorCodes.FaseConcluidaAlterada));
    }

    [Fact]
    public void Conferir_DestinoInexistente_NaoEmiteCausa()
    {
        AlteracoesDoDocumento alteracoes = new([new("/formularios", "NOVO", null, "/formularios/0", TipoDaAlteracao.ParteIncluida)]);
        ConferenciaDosFormulariosDeFaseConcluida.Conferir(alteracoes,
            [new FormularioNoDocumento(0, "NOVO", "inexistente")], [], Andamento(Fase(true))).Should().BeEmpty();
    }

    [Fact]
    public void Conferir_FaseNovaNaMesmaRetificacao_NaoEmiteCausa()
    {
        AlteracoesDoDocumento alteracoes = new([
            new("/cronograma/fases", "destino", null, "/cronograma/fases/1", TipoDaAlteracao.ParteIncluida),
            new("/formularios", "NOVO", null, "/formularios/0", TipoDaAlteracao.ParteIncluida)]);
        ConferenciaDosFormulariosDeFaseConcluida.Conferir(alteracoes,
            [new FormularioNoDocumento(0, "NOVO", "destino")], [], Andamento(Fase(true))).Should().BeEmpty();
    }

    [Fact]
    public void Conferir_VariosFormularios_AssociaDestinoPelaPosicao()
    {
        AlteracoesDoDocumento alteracoes = new([
            new("/formularios", "PRIMEIRO", null, "/formularios/0", TipoDaAlteracao.ParteIncluida),
            new("/formularios", "SEGUNDO", null, "/formularios/1", TipoDaAlteracao.ParteIncluida)]);
        IReadOnlyList<FieldError> causas = ConferenciaDosFormulariosDeFaseConcluida.Conferir(alteracoes,
            [new FormularioNoDocumento(1, "SEGUNDO", "destino"), new FormularioNoDocumento(0, "PRIMEIRO", "inscricao")],
            [], Andamento(Fase(false), OutraFase(true)));
        causas.Select(static c => (c.Field, c.Error.Code)).Should().Equal(("/formularios/1", RetificacaoErrorCodes.FaseConcluidaAlterada));
        causas[0].Error.Message.Should().Contain("SEGUNDO");
    }

    private static AndamentoDasFases Andamento(params FaseCronograma[] fases)
    {
        DadosDaExecucao dados = new() { Instante = Instante, FasesIniciadas = new([.. fases.Select(f => new KeyValuePair<Guid, Guid?>(f.TipoFaseOrigemId, f.UnidadeResponsavel?.OrigemId))]), ItensPublicados = new HashSet<IdentidadeDoItemDoEdital>() };
        return new AndamentoDasFases(fases, [], dados);
    }

    private static FaseCronograma OutraFase(bool concluida) => FaseCronograma.Criar(ChaveLocal.Criar("destino").Value!,
        OrigensDoTipoDeFaseDeTeste.Da(Guid.Parse("22222222-2222-7222-8222-222222222222"), "DESTINO", OrigemDataFase.NoEdital,
            agrupaEtapas: false, permitePedidoDeReenvio: false, coletaInscricao: false, coletaSolicitacaoIsencao: false),
        new DecisoesDeCronogramaDaFase(2, Inicio: Instante.AddDays(-5), Fim: Instante.AddDays(concluida ? -1 : 1), UnidadeResponsavel: UnidadesDeTeste.Ceps),
        new PublicacoesDaFase(Produtos: [], RegraRecurso: null), bancasRequeridas: []).Value!;

    private static FaseCronograma Fase(bool concluida) => FaseCronograma.Criar(ChaveLocal.Criar("inscricao").Value!,
        OrigensDoTipoDeFaseDeTeste.Da(Guid.Parse("11111111-1111-7111-8111-111111111111"), "INSCRICAO", OrigemDataFase.NoEdital,
            agrupaEtapas: false, permitePedidoDeReenvio: false, coletaInscricao: false, coletaSolicitacaoIsencao: false),
        new DecisoesDeCronogramaDaFase(1, Inicio: Instante.AddDays(-5), Fim: Instante.AddDays(concluida ? -1 : 1), UnidadeResponsavel: UnidadesDeTeste.Ceps),
        new PublicacoesDaFase(Produtos: [], RegraRecurso: null), bancasRequeridas: []).Value!;
}
