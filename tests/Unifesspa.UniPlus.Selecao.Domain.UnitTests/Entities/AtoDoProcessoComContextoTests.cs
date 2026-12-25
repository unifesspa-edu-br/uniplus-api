namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class AtoDoProcessoComContextoTests
{
    private static readonly DateTimeOffset Agora = new(2026, 12, 10, 12, 0, 0, TimeSpan.Zero);

    private static IdentidadeDoItemDoEdital Item(PapelDaPublicacaoPrevista papel = PapelDaPublicacaoPrevista.Definitivo) =>
        IdentidadeDoItemDoEdital.DaFase(FaseDeTeste.Criar(1, "FASE"), ProdutoDaFase.Criar("RESULTADO", papel));

    private static NovoAtoDoProcesso Novo(PublicacaoDoItemDoEdital publicacao) => new(
        Guid.NewGuid(), Guid.NewGuid(), "RESULTADO", "Resultado", null, new DateOnly(2026, 12, 10),
        "Diretor", "unidade", "processo", Guid.NewGuid(), [], publicacao);

    private static ContextoDaPublicacao Contexto() => new(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());

    [Theory]
    [InlineData(true, false, false)]
    [InlineData(false, true, false)]
    [InlineData(false, false, true)]
    public void Contexto_IdentificadorVazio_Recusa(bool chamadaVazia, bool versaoVazia, bool bancaVazia)
    {
        Action criar = () => _ = new ContextoDaPublicacao(chamadaVazia ? Guid.Empty : Guid.NewGuid(),
            versaoVazia ? Guid.Empty : Guid.NewGuid(), bancaVazia ? Guid.Empty : Guid.NewGuid());
        criar.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Contexto_MesmosIdentificadores_TemIgualdadePorValor()
    {
        ContextoDaPublicacao contexto = Contexto();
        ContextoDaPublicacao igual = new(contexto.ChamadaId, contexto.VersaoDaConfiguracaoId, contexto.BancaId);
        contexto.Should().Be(igual);
    }

    [Fact]
    public void Registrar_ItemSemPapelComContexto_GuardaOItemNaOcorrencia()
    {
        IdentidadeDoItemDoEdital item = IdentidadeDoItemDoEdital.DaFase(FaseDeTeste.Criar(1, "FASE"), ProdutoDaFase.Criar("CONVOCACAO", null));
        ContextoDaPublicacao contexto = new(Guid.NewGuid(), Guid.NewGuid());

        AtoDoProcesso ato = AtoDoProcesso.Registrar(Novo(PublicacaoDoItemDoEdital.Original(item, 1, contexto: contexto)), Agora).Value!;

        ato.OcorrenciaDaPublicacao.Should().Be(new OcorrenciaDaPublicacao(item.Chave, contexto.ChamadaId, null));
        ato.ItemDoEdital.Should().BeNull("a coluna do ato é só da publicação sem chamada");
    }

    [Fact]
    public void Original_PrimeiroCicloComContexto_NaoTemAntecessora()
    {
        PublicacaoDoItemDoEdital publicacao = PublicacaoDoItemDoEdital.Original(Item(), 1, contexto: Contexto());
        publicacao.PublicacaoSubstituidaId.Should().BeNull();
    }

    [Fact]
    public void Original_SegundoCicloComContextoExigeAntecessora_RecusaAusencia()
    {
        Action criar = () => PublicacaoDoItemDoEdital.Original(Item(), 2, contexto: Contexto());
        criar.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Original_PrimeiroCicloComAntecessora_Recusa()
    {
        Action criar = () => PublicacaoDoItemDoEdital.Original(Item(), 1, Guid.NewGuid(), Contexto());
        criar.Should().Throw<ArgumentException>();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Original_CicloMenorQueUm_Recusa(int ciclo)
    {
        Action criar = () => PublicacaoDoItemDoEdital.Original(Item(), ciclo, contexto: Contexto());
        criar.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void Registrar_PublicacaoComContexto_ExpõeOcorrenciaEGuardaIdentidadeNaExtensao()
    {
        IdentidadeDoItemDoEdital item = Item();
        ContextoDaPublicacao contexto = Contexto();
        Guid anterior = Guid.NewGuid();
        AtoDoProcesso ato = AtoDoProcesso.Registrar(Novo(PublicacaoDoItemDoEdital.Original(item, 2, anterior, contexto)), Agora).Value!;
        ato.OcorrenciaDaPublicacao.Should().Be(new OcorrenciaDaPublicacao(item.Chave, contexto.ChamadaId, contexto.BancaId));
        ato.PublicacaoComContexto!.Ciclo.Should().Be(2);
        ato.PublicacaoComContexto.PublicacaoSubstituidaId.Should().Be(anterior);
        ato.ItemDoEdital.Should().BeNull();
        ato.CicloDoItem.Should().BeNull();
        ato.PublicacaoSubstituidaId.Should().BeNull();
        ato.AtoCorrigidoId.Should().BeNull();
    }

    [Fact]
    public void ParaDivulgar_PublicacaoComContextoNoSegundoCiclo_MarcaSubstituicao()
    {
        Guid anterior = Guid.NewGuid();
        AtoDoProcesso ato = AtoDoProcesso.Registrar(Novo(PublicacaoDoItemDoEdital.Original(Item(), 2, anterior, Contexto())), Agora).Value!;
        CertameDivulgado divulgado = CertameDivulgado.Criar(ato.ProcessoSeletivoId,
            new(1, Guid.NewGuid(), "hash", "1", "{}", Agora), new("processo", "Processo", null, [], Agora, Agora.AddDays(1)));
        divulgado.AbrirEntradaDoAto(new(anterior, null, "Resultado", null, null, null, new DateOnly(2026, 12, 10)));

        divulgado.AbrirEntradaDoAto(ato.ParaDivulgar(null));

        divulgado.AtosDivulgados[0].SubstituidaPor!.AtoId.Should().Be(ato.Id);
    }

    [Fact]
    public void Registrar_DuasBancasNaMesmaChamadaECiclo_TemOcorrenciasDistintas()
    {
        IdentidadeDoItemDoEdital item = Item();
        ContextoDaPublicacao contexto = Contexto();
        ContextoDaPublicacao outro = new(contexto.ChamadaId, contexto.VersaoDaConfiguracaoId, Guid.NewGuid());
        AtoDoProcesso primeiro = AtoDoProcesso.Registrar(Novo(PublicacaoDoItemDoEdital.Original(item, 1, contexto: contexto)), Agora).Value!;
        AtoDoProcesso segundo = AtoDoProcesso.Registrar(Novo(PublicacaoDoItemDoEdital.Original(item, 1, contexto: outro)), Agora).Value!;
        primeiro.OcorrenciaDaPublicacao.Should().NotBe(segundo.OcorrenciaDaPublicacao);
    }

    [Fact]
    public void Registrar_ConsolidadoEBanca_TemOcorrenciasDistintas()
    {
        IdentidadeDoItemDoEdital item = Item();
        ContextoDaPublicacao contexto = Contexto();
        ContextoDaPublicacao consolidado = new(contexto.ChamadaId, contexto.VersaoDaConfiguracaoId);
        AtoDoProcesso primeiro = AtoDoProcesso.Registrar(Novo(PublicacaoDoItemDoEdital.Original(item, 1, contexto: contexto)), Agora).Value!;
        AtoDoProcesso segundo = AtoDoProcesso.Registrar(Novo(PublicacaoDoItemDoEdital.Original(item, 1, contexto: consolidado)), Agora).Value!;
        primeiro.OcorrenciaDaPublicacao.Should().NotBe(segundo.OcorrenciaDaPublicacao);
    }

    [Fact]
    public void Registrar_PreliminaresRepetidos_Recusa()
    {
        Guid preliminar = Guid.NewGuid();
        NovoAtoDoProcesso novo = Novo(PublicacaoDoItemDoEdital.Original(Item(), 1, contexto: Contexto())) with { PreliminaresDoDefinitivo = [preliminar, preliminar] };
        Action registrar = () => AtoDoProcesso.Registrar(novo, Agora);
        registrar.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Registrar_DefinitivoCompondoASiMesmo_Recusa()
    {
        NovoAtoDoProcesso novo = Novo(PublicacaoDoItemDoEdital.Original(Item(), 1, contexto: Contexto()));
        novo = novo with { PreliminaresDoDefinitivo = [novo.AtoId] };
        Action registrar = () => AtoDoProcesso.Registrar(novo, Agora);
        registrar.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Registrar_DefinitivoComPreliminaresDistintos_GuardaIdentificadores()
    {
        Guid[] preliminares = [Guid.NewGuid(), Guid.NewGuid()];
        Guid[] esperados = [.. preliminares];
        NovoAtoDoProcesso novo = Novo(PublicacaoDoItemDoEdital.Original(Item(), 1, contexto: Contexto())) with { PreliminaresDoDefinitivo = preliminares };
        AtoDoProcesso ato = AtoDoProcesso.Registrar(novo, Agora).Value!;
        preliminares[0] = Guid.NewGuid();
        ato.PreliminaresDoDefinitivo.Select(p => p.AtoPreliminarId).Should().Equal(esperados);
    }

    [Fact]
    public void Registrar_CicloSeguinteSubstituindoOProprioAto_Recusa()
    {
        NovoAtoDoProcesso novo = Novo(PublicacaoDoItemDoEdital.Original(Item(), 2, Guid.NewGuid(), Contexto()));
        novo = novo with { PublicacaoDoItem = PublicacaoDoItemDoEdital.Original(Item(), 2, novo.AtoId, Contexto()) };
        Action registrar = () => AtoDoProcesso.Registrar(novo, Agora);
        registrar.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Registrar_DefinitivoSemPreliminares_Aceita()
    {
        AtoDoProcesso ato = AtoDoProcesso.Registrar(Novo(PublicacaoDoItemDoEdital.Original(Item(), 1, contexto: Contexto())), Agora).Value!;
        ato.PreliminaresDoDefinitivo.Should().BeEmpty();
    }
}
