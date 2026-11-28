namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class AtoDoProcessoComCicloDoItemTests
{
    private static readonly DateTimeOffset Agora = new(2026, 12, 10, 12, 0, 0, TimeSpan.Zero);

    private static IdentidadeDoItemDoEdital Item() =>
        IdentidadeDoItemDoEdital.DaFase(
            FaseDeTeste.Criar(1, "FASE"),
            ProdutoDaFase.Criar("RESULTADO_PRELIMINAR", PapelDaPublicacaoPrevista.Preliminar));

    private static NovoAtoDoProcesso Novo(PublicacaoDoItemDoEdital? publicacao, Guid? atoCorrigidoId = null) =>
        new(
            AtoId: Guid.CreateVersion7(),
            ProcessoSeletivoId: Guid.CreateVersion7(),
            TipoCodigo: "RESULTADO",
            TipoNome: "Resultado",
            Numero: "3/2026",
            DataDoAto: new DateOnly(2026, 12, 10),
            Assinante: "Diretor do CEPS",
            IdentificadorNoEnderecoWebDaUnidadeAdministradora: "ceps",
            IdentificadorLegivelDoProcesso: "psm-medicina-2027",
            DocumentoPrincipalId: Guid.CreateVersion7(),
            Anexos: [],
            PublicacaoDoItem: publicacao,
            AtoCorrigidoId: atoCorrigidoId,
            MotivoDaCorrecao: atoCorrigidoId is null ? null : "Erro de grafia");

    [Fact(DisplayName = "A publicação original do primeiro ciclo grava o item e o ciclo, sem publicação substituída")]
    public void Registrar_OriginalDoPrimeiroCiclo_GravaItemECiclo()
    {
        IdentidadeDoItemDoEdital item = Item();

        AtoDoProcesso ato = AtoDoProcesso.Registrar(Novo(PublicacaoDoItemDoEdital.Original(item, 1)), Agora).Value!;

        ato.ItemDoEdital.Should().Be(item.Chave);
        ato.CicloDoItem.Should().Be(1);
        ato.PublicacaoSubstituidaId.Should().BeNull();
    }

    [Fact(DisplayName = "A publicação original de ciclo seguinte grava o ciclo e a publicação que substitui")]
    public void Registrar_OriginalDeCicloSeguinte_GravaASubstituida()
    {
        Guid anterior = Guid.CreateVersion7();

        AtoDoProcesso ato = AtoDoProcesso.Registrar(Novo(PublicacaoDoItemDoEdital.Original(Item(), 2, anterior)), Agora).Value!;

        ato.CicloDoItem.Should().Be(2);
        ato.PublicacaoSubstituidaId.Should().Be(anterior);
    }

    [Fact(DisplayName = "A correção do item grava o item e o ato corrigido, sem ciclo")]
    public void Registrar_CorrecaoDoItem_SemCiclo()
    {
        IdentidadeDoItemDoEdital item = Item();
        Guid corrigido = Guid.CreateVersion7();

        Result<AtoDoProcesso> resultado = AtoDoProcesso.Registrar(Novo(PublicacaoDoItemDoEdital.Correcao(item), corrigido), Agora);

        resultado.Value!.ItemDoEdital.Should().Be(item.Chave);
        resultado.Value.AtoCorrigidoId.Should().Be(corrigido);
        resultado.Value.CicloDoItem.Should().BeNull();
        resultado.Value.PublicacaoSubstituidaId.Should().BeNull();
    }

    [Fact(DisplayName = "O ato sem item não tem ciclo nem publicação substituída")]
    public void Registrar_SemItem_SemCiclo()
    {
        AtoDoProcesso ato = AtoDoProcesso.Registrar(Novo(null), Agora).Value!;

        ato.ItemDoEdital.Should().BeNull();
        ato.CicloDoItem.Should().BeNull();
        ato.PublicacaoSubstituidaId.Should().BeNull();
    }

    [Fact(DisplayName = "Ciclo na publicação que corrige outro ato é violação de programação")]
    public void Registrar_CicloEmCorrecao_Lanca()
    {
        Func<Result<AtoDoProcesso>> registrar = () => AtoDoProcesso.Registrar(
            Novo(PublicacaoDoItemDoEdital.Original(Item(), 1), Guid.CreateVersion7()), Agora);

        registrar.Should().Throw<ArgumentException>();
    }

    [Fact(DisplayName = "Publicação do item sem ato corrigido e sem ciclo é violação de programação")]
    public void Registrar_OriginalSemCiclo_Lanca()
    {
        Func<Result<AtoDoProcesso>> registrar = () => AtoDoProcesso.Registrar(
            Novo(PublicacaoDoItemDoEdital.Correcao(Item())), Agora);

        registrar.Should().Throw<ArgumentException>();
    }
}
