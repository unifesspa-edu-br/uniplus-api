namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Retificacao;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Retificacao.FaseDaRetificacaoDeTeste;

/// <summary>A lista de ciclos novos do pedido: vazia é nenhum, o mesmo item não se repete, e só os itens da versão publicada resolvem.</summary>
public sealed class CiclosNovosDeclaradosTests
{
    private const string Materia = "RESULTADO_PROVA";
    private const string OutraMateria = "RESULTADO_ANALISE";

    [Fact(DisplayName = "Lista vazia é nenhum ciclo novo")]
    public void ListaVazia_ENenhum()
    {
        Result<CiclosNovosDeclarados> resultado = CiclosNovosDeclarados.Criar([]);

        resultado.IsSuccess.Should().BeTrue();
        resultado.Value!.Itens.Should().BeEmpty();
        CiclosNovosDeclarados.Nenhum.Itens.Should().BeEmpty();
    }

    [Fact(DisplayName = "Itens diferentes são aceitos na ordem do pedido")]
    public void ItensDiferentes_SaoAceitos()
    {
        CicloNovoDeclarado primeiro = Ciclo(0, "prova", Materia, PapelDaPublicacaoPrevista.Preliminar);
        CicloNovoDeclarado segundo = Ciclo(1, "prova", OutraMateria, PapelDaPublicacaoPrevista.Preliminar);
        CicloNovoDeclarado outroLugar = Ciclo(2, "resultado", Materia, PapelDaPublicacaoPrevista.Preliminar);

        Result<CiclosNovosDeclarados> resultado = CiclosNovosDeclarados.Criar([primeiro, segundo, outroLugar]);

        resultado.Value!.Itens.Should().Equal(primeiro, segundo, outroLugar);
    }

    [Fact(DisplayName = "A segunda ocorrência do mesmo item é recusada na posição dela")]
    public void ItemRepetido_ERecusadoNaSegundaOcorrencia()
    {
        Result<CiclosNovosDeclarados> resultado = CiclosNovosDeclarados.Criar(
            [Ciclo(0, "prova", Materia, PapelDaPublicacaoPrevista.Preliminar), Ciclo(1, "prova", OutraMateria, PapelDaPublicacaoPrevista.Preliminar), Ciclo(2, "prova", Materia, PapelDaPublicacaoPrevista.Preliminar)]);

        FieldError recusa = resultado.Errors.Should().ContainSingle().Subject;
        recusa.Field.Should().Be("ciclosNovos[2]");
        recusa.Error.Code.Should().Be(CodigosDeValidacao.Regra);
    }

    [Fact(DisplayName = "Cada repetição é recusada, e a primeira ocorrência nunca")]
    public void Repeticoes_SaoRecusadasUmaPorUma()
    {
        Result<CiclosNovosDeclarados> resultado = CiclosNovosDeclarados.Criar(
            [Ciclo(0, "prova", Materia, PapelDaPublicacaoPrevista.Preliminar), Ciclo(1, "prova", Materia, PapelDaPublicacaoPrevista.Preliminar), Ciclo(2, "prova", Materia, PapelDaPublicacaoPrevista.Preliminar)]);

        resultado.Errors.Select(static e => e.Field).Should().Equal("ciclosNovos[1]", "ciclosNovos[2]");
    }

    [Fact(DisplayName = "O mesmo tipo de ato em outro lugar ou com outro papel não é repetição")]
    public void MesmoAtoEmOutroLugarOuPapel_NaoERepeticao()
    {
        Result<CiclosNovosDeclarados> resultado = CiclosNovosDeclarados.Criar(
            [Ciclo(0, "prova", Materia, PapelDaPublicacaoPrevista.Preliminar), Ciclo(1, "resultado", Materia, PapelDaPublicacaoPrevista.Preliminar), Ciclo(2, "prova", Materia, PapelDaPublicacaoPrevista.Definitivo)]);

        resultado.IsSuccess.Should().BeTrue();
    }

    [Fact(DisplayName = "A mesma chave em fase e em etapa não é repetição")]
    public void MesmaChaveEmFaseEEtapa_NaoERepeticao()
    {
        CicloNovoDeclarado daFase = CicloNovoDeclarado.Criar(0, "prova", null, Materia, PapelDaPublicacaoPrevista.Preliminar).Value!;
        CicloNovoDeclarado daEtapa = CicloNovoDeclarado.Criar(1, null, "prova", Materia, PapelDaPublicacaoPrevista.Preliminar).Value!;

        CiclosNovosDeclarados.Criar([daFase, daEtapa]).IsSuccess.Should().BeTrue();
    }

    [Fact(DisplayName = "Devolve os itens que existem na versão publicada e ignora os que não existem")]
    public void ItensNaVersao_IgnoraOsInexistentes()
    {
        ProdutoDaFase preliminar = Preliminar(Materia);
        FaseCronograma prova = Fase(2, "PROVA", produtos: [preliminar]);
        CiclosNovosDeclarados declarados = CiclosNovosDeclarados.Criar(
            [Ciclo(0, "prova", Materia, PapelDaPublicacaoPrevista.Preliminar), Ciclo(1, "prova", OutraMateria, PapelDaPublicacaoPrevista.Preliminar), Ciclo(2, "outra", Materia, PapelDaPublicacaoPrevista.Preliminar)]).Value!;

        declarados.ItensNaVersao([prova], []).Should().BeEquivalentTo([Item(prova, preliminar)]);
    }

    [Fact(DisplayName = "Sem declaração nenhum item resolve")]
    public void SemDeclaracao_NaoResolveNada() =>
        CiclosNovosDeclarados.Nenhum.ItensNaVersao([Fase(2, "PROVA", produtos: [Preliminar(Materia)])], []).Should().BeEmpty();

    private static CicloNovoDeclarado Ciclo(int posicao, string faseChave, string atoCodigo, PapelDaPublicacaoPrevista papel) =>
        CicloNovoDeclarado.Criar(posicao, faseChave, null, atoCodigo, papel).Value!;
}
