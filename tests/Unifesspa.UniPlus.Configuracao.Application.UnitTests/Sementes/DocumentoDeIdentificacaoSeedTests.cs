namespace Unifesspa.UniPlus.Configuracao.Application.UnitTests.Sementes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Configuracao.Infrastructure.Persistence.Seed;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.ValueObjects;

public class DocumentoDeIdentificacaoSeedTests
{
    [Fact]
    public void Seed_DocumentoDeIdentificacao_TemOitoOpcoesEProtegeNumero()
    {
        DadoCandidatoSeedItem escolha = DadoCandidatoSeed.Itens.Single(static f => f.Codigo == "DOCUMENTO_IDENTIFICACAO");
        escolha.Dominio.Should().Be(TipoDoDado.Opcao);
        escolha.FonteValores.Should().Be(FonteValoresDado.Catalogo);
        DadoValorDominioSeed.Itens.Where(v => v.DadoCandidatoId == escolha.Id).OrderBy(static v => v.Ordem).Select(static v => v.Codigo)
            .Should().Equal("RG", "CIN", "CNH", "CARTEIRA_DE_TRABALHO", "CARTEIRA_CONSELHO_PROFISSIONAL", "PASSAPORTE", "IDENTIDADE_FUNCIONAL", "IDENTIDADE_MILITAR");
        DadoCandidatoSeed.Itens.Single(static f => f.Codigo == "DOCUMENTO_IDENTIFICACAO_NUMERO").ClassificacaoProtecao.Should().Be(ClassificacaoDeProtecao.Identificador);
        ConjuntoBasicoDaInscricao.Dados.Should().BeSubsetOf(DadoCandidatoSeed.Itens.Select(static f => f.Codigo));
    }
    [Fact]
    public void Semantica_OpcoesForaDoCatalogo_Recusa()
    {
        DadoCandidatoSeedItem escolha = DadoCandidatoSeed.Itens.Single(static f => f.Codigo == "DOCUMENTO_IDENTIFICACAO");
        string[] valores = [.. DadoValorDominioSeed.Itens.Where(v => v.DadoCandidatoId == escolha.Id).Select(static v => v.Codigo)];
        DadoDoCatalogo dado = new(escolha.Codigo, escolha.Nome, escolha.Dominio, escolha.Cardinalidade, escolha.Origem,
            escolha.Binding, escolha.FonteValores, escolha.Escopo, true, [.. valores.Select(static v => new ValorDoCatalogo(v, v, true))], true);
        Dictionary<string, DadoDoCatalogo> catalogo = new(StringComparer.Ordinal) { [escolha.Codigo] = dado };
        Dictionary<string, DescritorDadoCandidato> vocabulario = new(StringComparer.Ordinal)
        {
            [escolha.Codigo] = DescritorDadoCandidato.Criar(escolha.Codigo, TipoDominioDado.CategoricoEstatico, valores).Value!,
        };
        OpcoesPermitidas restricao = new([new OpcoesCondicionadas(null, ["RG", "INVALIDO"])]);
        ConferenciaNoCatalogo.SemanticaDasRestricoes(dado, TipoDeCampo.EscolhaUnica, [restricao], catalogo, vocabulario,
            new Dictionary<string, DominioDeValores>(StringComparer.Ordinal)).Select(static e => (e.Field, e.Error.Code))
            .Should().Equal(("restricoes[0].entradas[0].valores", "PredicadoDnf.ValorForaDoDominio"));
    }
}
