namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services;

using AwesomeAssertions;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Comprovantes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static ComprovanteDeTeste;

/// <summary>
/// De quem são a ficha e o documento quando dois grupos têm uma pessoa com o mesmo id: cada um mostra a do próprio grupo. O nome do familiar
/// só é perguntado num grupo, porque o processo coleta cada dado uma vez; a pessoa do outro grupo sai com o número. Pessoas fictícias.
/// </summary>
public sealed class PessoaDoDocumentoNoComprovanteTests
{
    private const string Familia = "FAMILIA";
    private const string Dependentes = "DEPENDENTES";
    private const string Nome = "NOME_MEMBRO_FAMILIA";
    private const string NomeDoDependente = "NOME_DEPENDENTE";
    private const string MesmoId = "1";
    private const string DaFamilia = "Marina Exemplo";
    private const string Dependente = "Integrante 1";

    // Os documentos de um conjunto são todos da mesma fase.
    private static readonly Guid Fase = Guid.CreateVersion7();

    [Fact(DisplayName = "A ficha de cada grupo mostra a pessoa dele")]
    public void Montar_MesmoIdEmDoisGrupos_CadaFichaComAPessoaDela() =>
        Montado(Regra(Dependentes)).Secoes.SelectMany(static s => s.Grupos)
            .ToDictionary(static g => g.Codigo, static g => g.Ocorrencias.Single().Titulo)
            .Should().Equal(new Dictionary<string, string> { [Familia] = DaFamilia, [Dependentes] = Dependente });

    [Theory(DisplayName = "O documento mostra a pessoa do grupo por que a exigência se repete")]
    [InlineData(Familia, DaFamilia)]
    [InlineData(Dependentes, Dependente)]
    public void Montar_ExigenciaQueSeRepete_MostraAPessoaDoGrupo(string grupo, string pessoa) => Pessoa(Regra(grupo)).Should().Be(pessoa);

    [Fact(DisplayName = "O documento de um conjunto que se repete por pessoa mostra a pessoa do grupo do conjunto")]
    public void Montar_RepeticaoDoConjunto_MostraAPessoaDoGrupo() =>
        Pessoa(RegraDeComprovacao.CriarGrupo(new(FormaDeComprovacao.TodosOsItens, null, null), 0, [], [Regra(null), Regra(null, ordem: 1)], Dependentes).Value!)
            .Should().Be(Dependente);

    [Fact(DisplayName = "Sem saber o grupo da pessoa, o documento sai sem nome: a exigência não se repete ou não é da versão")]
    public void Montar_SemGrupo_NaoMostraPessoa()
    {
        Pessoa(Regra(null)).Should().BeNull();
        Montado(Regra(Familia), exigencia: Guid.CreateVersion7()).Documentos.Should().ContainSingle().Which.Integrante.Should().BeNull();
    }

    private static string? Pessoa(RegraDeComprovacao regra) => Montado(regra).Documentos.Should().ContainSingle().Which.Integrante;

    // O documento é o da primeira exigência da regra, salvo o que o teste diz.
    private static FormularioNoComprovanteDto Montado(RegraDeComprovacao regra, Guid? exigencia = null)
    {
        EnvelopeReidratado versao = Envelope(grupos: [Grupo(Familia, 1, Nome), Grupo(Dependentes, 2, NomeDoDependente)]);
        EnvelopeReidratado comARegra = new(ConfiguracaoPublicadaDeTeste.ComExigencias(versao.Configuracao, [regra]), versao.Dados,
            versao.HashDocumento, versao.FusoHorario, null, null, versao.DadosDeCatalogo);
        Inscricao inscricao = UmaInscricao();
        Guid pedida = exigencia ?? (regra.DocumentoExigido ?? regra.Itens[0].DocumentoExigido)!.Id;
        return Montar(inscricao, EmitidoCom(inscricao, pedida), comARegra).Formulario;
    }

    private static ComprovanteInscricao EmitidoCom(Inscricao inscricao, Guid exigencia) => ComprovanteInscricao.Emitir(inscricao.Id, "00000001", Instante,
        PreenchimentoDoCandidato.Criar(OpcoesDeCursoDaInscricao.Reidratar(null, null), Respostas(), new Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>>
        {
            [Familia] = [new(MesmoId, Respostas((Nome, DaFamilia)))],
            [Dependentes] = [new(MesmoId, Respostas((NomeDoDependente, "José Exemplo")))],
        }, []),
        Respostas(), [new DocumentoDoComprovante(exigencia, "RG", "RG", true, "SATISFEITA", MesmoId, null, [])], ModalidadesDoEnvio.DoComprovante(null, null));

    private static RegraDeComprovacao Regra(string? grupo, int ordem = 0) => RegraDeComprovacao.CriarRegraDeDocumento(
        DocumentoExigidoDeTeste.Novo().NaFase(Fase).Criar().Value!, ordem, grupoDoFormularioParaRepeticao: grupo).Value!;

    private static GrupoColetado Grupo(string codigo, int ordem, string nome) =>
        GrupoColetadoDeTeste.Agrupando(codigo, ordem).ComOcorrencias(1, null).ComCampos(Texto(nome, "Nome", 0)).Construir();
}
