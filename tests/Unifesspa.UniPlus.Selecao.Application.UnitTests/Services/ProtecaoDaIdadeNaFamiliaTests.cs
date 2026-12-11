namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services;

using System.Text.Json;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Authorization.Projecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Domain.Entities;

public sealed class ProtecaoDaIdadeNaFamiliaTests
{
    [Theory]
    [InlineData(true, false, true, false)]
    [InlineData(false, true, false, true)]
    public void Secoes_PermissoesCruzadas_RespeitaFonteDeCadaPessoa(bool candidata, bool membro, bool mostraCandidata, bool mostraMembro)
    {
        DadosDaVersao dados = Versao();
        IPermissoesDaProjecao decisoes = Permissoes(candidata, membro, true);
        IReadOnlyList<SecaoDaInscricaoDto> secoes = Projetar(dados, decisoes, [Pessoa("candidata", "PROPRIO_CANDIDATO"), Pessoa("irma", "IRMA")]);
        TemIdade(secoes, "candidata").Should().Be(mostraCandidata);
        TemIdade(secoes, "irma").Should().Be(mostraMembro);
    }

    [Fact]
    public void Secoes_ProtecaoDoDerivadoNegada_OmiteMesmoComFontePermitida()
    {
        IReadOnlyList<SecaoDaInscricaoDto> secoes = Projetar(Versao(), Permissoes(true, true, false), [Pessoa("candidata", "PROPRIO_CANDIDATO")]);
        TemIdade(secoes, "candidata").Should().BeFalse();
    }

    [Fact]
    public void Secoes_ParentescoDesconhecido_ExigeAsDuasFontes()
    {
        OcorrenciaDeGrupoInscricao[] pessoas = [Pessoa("candidata", "PROPRIO_CANDIDATO"), Pessoa("incerta", "DESCONHECIDO")];
        TemIdade(Projetar(Versao(), Permissoes(true, false, true), pessoas), "incerta").Should().BeFalse();
        TemIdade(Projetar(Versao(), Permissoes(true, true, true), pessoas), "incerta").Should().BeTrue();
    }

    [Fact]
    public void Secoes_DerivadosComProtecoesDiferentes_ExigePermissaoDeCadaUm()
    {
        IReadOnlyList<SecaoDaInscricaoDto> secoes = Projetar(Versao(), Permissoes(false, true, true), [Pessoa("irma", "IRMA")], incluiCandidata: false);
        Codigos(secoes, "irma").Should().Contain(IdadeDoMembro.Idade).And.NotContain(IdadeDoMembro.Maioridade);
    }

    [Fact]
    public void Secoes_FonteSensivelSemBaseLegal_OmiteDerivadosDaCandidata()
    {
        DadosDaVersao versao = Versao();
        DadoDoProcesso nascimento = versao.Coletados["DATA_NASCIMENTO"] with { BaseLegal = null };
        versao = versao with { Coletados = new Dictionary<string, DadoDoProcesso> { ["DATA_NASCIMENTO"] = nascimento } };
        IReadOnlyList<SecaoDaInscricaoDto> secoes = Projetar(versao, Permissoes(true, true, true), [Pessoa("candidata", "PROPRIO_CANDIDATO")]);
        TemIdade(secoes, "candidata").Should().BeFalse();
    }

    [Fact]
    public void Secoes_GruposComMesmoIdDePessoa_UsaProtecaoDoProprioGrupo()
    {
        DadosDaVersao versao = Versao();
        GrupoDoProcesso familia = versao.Grupos.Single() with { IncluiCandidato = false };
        GrupoDoProcesso outro = GrupoComNascimentoSensivel(familia);
        versao = versao with { Grupos = [familia, outro] };
        Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>> grupos = new() { ["FAMILIA"] = [Pessoa("pessoa", "IRMA")], ["OUTRO"] = [Pessoa("pessoa", "IRMA")] };
        IReadOnlyList<SecaoDaInscricaoDto> secoes = ItensDaInscricao.Secoes(new Dictionary<string, JsonElement>(), grupos, versao, false, FormaDoIdentificador.Mascarado, Permissoes(false, true, true));
        secoes.SelectMany(static s => s.Grupos).Single(g => g.Codigo == "FAMILIA").Ocorrencias.Single().Itens.Should().Contain(i => i.DadoCodigo == IdadeDoMembro.Idade);
        secoes.SelectMany(static s => s.Grupos).Single(g => g.Codigo == "OUTRO").Ocorrencias.Single().Itens.Should().NotContain(i => i.DadoCodigo == IdadeDoMembro.Idade);
    }

    private static GrupoDoProcesso GrupoComNascimentoSensivel(GrupoDoProcesso grupo) => grupo with
    {
        Codigo = "OUTRO",
        Subitens = new Dictionary<string, DadoDoProcesso>
        {
            [IdadeDoMembro.Nascimento] = Dado(IdadeDoMembro.Nascimento, ClassificacaoDeProtecao.Sensivel),
        },
    };

    private static IReadOnlyList<SecaoDaInscricaoDto> Projetar(DadosDaVersao dados, IPermissoesDaProjecao decisoes, OcorrenciaDeGrupoInscricao[] pessoas, bool incluiCandidata = true) =>
        ItensDaInscricao.Permitidas(ItensDaInscricao.Secoes(new Dictionary<string, JsonElement>(),
            new Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>> { ["FAMILIA"] = pessoas },
            incluiCandidata ? dados : dados with { Grupos = [dados.Grupos.Single() with { IncluiCandidato = false }] }, false, FormaDoIdentificador.Mascarado, decisoes), decisoes);

    private static bool TemIdade(IReadOnlyList<SecaoDaInscricaoDto> secoes, string id) => Codigos(secoes, id).Contains(IdadeDoMembro.Idade);

    private static IEnumerable<string> Codigos(IReadOnlyList<SecaoDaInscricaoDto> secoes, string id) => secoes.SelectMany(static s => s.Grupos)
        .SelectMany(static g => g.Ocorrencias).Where(o => o.Id == id).SelectMany(static o => o.Itens).Select(static i => i.DadoCodigo);

    private static OcorrenciaDeGrupoInscricao Pessoa(string id, string parentesco) => new(id,
        new Dictionary<string, JsonElement> { [CandidatoComoMembro.DadoParentesco] = JsonSerializer.SerializeToElement(parentesco) })
    {
        Calculadas = new Dictionary<string, RespostaCalculadaComData>
        {
            [IdadeDoMembro.Idade] = new(JsonSerializer.SerializeToElement(18), new DateOnly(2027, 1, 29)),
            [IdadeDoMembro.Maioridade] = new(JsonSerializer.SerializeToElement(true), new DateOnly(2027, 1, 29))
        },
    };

    private static DadosDaVersao Versao()
    {
        DadoDoProcesso parentesco = Dado(CandidatoComoMembro.DadoParentesco, ClassificacaoDeProtecao.Publico) with
        {
            Opcoes = new Dictionary<string, string> { ["PROPRIO_CANDIDATO"] = "Próprio candidato", ["IRMA"] = "Irmã" },
        };
        GrupoDoProcesso grupo = new("FAMILIA", "Família", null, 0,
            new Dictionary<string, DadoDoProcesso> { [parentesco.Codigo] = parentesco, [IdadeDoMembro.Nascimento] = Dado(IdadeDoMembro.Nascimento, ClassificacaoDeProtecao.Pessoal) }, true);
        return new(new Dictionary<string, DadoDoProcesso> { ["DATA_NASCIMENTO"] = Dado("DATA_NASCIMENTO", ClassificacaoDeProtecao.Sensivel) }, [grupo],
            new Dictionary<string, DadoDoProcesso>
            {
                [IdadeDoMembro.Idade] = Dado(IdadeDoMembro.Idade, ClassificacaoDeProtecao.Interno),
                [IdadeDoMembro.Maioridade] = Dado(IdadeDoMembro.Maioridade, ClassificacaoDeProtecao.Sensivel)
            }, new Dictionary<string, string>());
    }

    private static DadoDoProcesso Dado(string codigo, ClassificacaoDeProtecao classificacao) => new(codigo, codigo, codigo,
        FormaDoValorDoItem.Texto, null, classificacao, "BASE", null, 0, new Dictionary<string, string>(), false);

    private static IPermissoesDaProjecao Permissoes(bool candidata, bool membro, bool derivado)
    {
        IPermissoesDaProjecao permissoes = Substitute.For<IPermissoesDaProjecao>();
        permissoes.Permite(NaturezaDoItem.Dado, ClassificacaoDeProtecao.Publico).Returns(true);
        permissoes.Permite(NaturezaDoItem.Dado, ClassificacaoDeProtecao.Sensivel).Returns(candidata);
        permissoes.Permite(NaturezaDoItem.Dado, ClassificacaoDeProtecao.Pessoal).Returns(membro);
        permissoes.Permite(NaturezaDoItem.Dado, ClassificacaoDeProtecao.Interno).Returns(derivado);
        return permissoes;
    }
}
