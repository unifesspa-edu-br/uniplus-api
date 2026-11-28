namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using System.Text;
using System.Text.Json.Nodes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Conformidade;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Publicacao;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Cenarios;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// Identificador legível do processo seletivo: livre em rascunho e exigido para gerar versão. Depois da
/// publicação, a configuração só muda pela retificação, que confere o identificador contra a versão
/// vigente (<see cref="Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao.ConferenciaDoIdentificadorDaRetificacao"/>).
/// </summary>
public sealed class ProcessoSeletivoIdentificadorLegivelTests
{
    private static readonly string HashFixo = string.Concat(Enumerable.Repeat("ab01234567", 7))[..64];
    private static readonly byte[] BytesCanonicos = Encoding.UTF8.GetBytes(new JsonObject { ["status"] = "ok" }.ToJsonString());
    private static readonly DateTimeOffset Agora = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);

    [Fact(DisplayName = "Criar sem identificador legível é recusado")]
    public void Criar_SemIdentificador_Recusa()
    {
        Action criar = () => ProcessoSeletivo.Criar(
            "PS 2026", TiposDeProcessoDeTeste.Sisu, OrigemCandidatos.InscricaoPropria, Guid.NewGuid(),
            UnidadeAdministradoraSnapshot.Criar("CEPS", "CEPS", "ceps", "Centro de Processos Seletivos", "ADMINISTRATIVA").Value!,
            LocalidadeRegente.Criar("1504208", "Marabá", "PA").Value!, default);

        criar.Should().Throw<ArgumentException>();
    }

    [Fact(DisplayName = "Em rascunho, o identificador pode ser trocado, mas nunca removido")]
    public void Rascunho_IdentificadorLivre()
    {
        ProcessoSeletivo processo = ProcessoConformeFactory.Criar();
        IdentificadorLegivel outro = Identificador("psiq-2026");

        processo.DefinirIdentificadorLegivel(outro).IsSuccess.Should().BeTrue();
        processo.Identidade.IdentificadorLegivel.Should().Be(outro);

        processo.DefinirIdentificadorLegivel(Identificador("psiq-2026b")).IsSuccess.Should().BeTrue();
        processo.Identidade.IdentificadorLegivel!.Value.Valor.Should().Be("psiq-2026b");

        Action remover = () => processo.DefinirIdentificadorLegivel(default);
        remover.Should().Throw<ArgumentException>();
        processo.Identidade.IdentificadorLegivel!.Value.Valor.Should().Be("psiq-2026b");
    }

    [Fact(DisplayName = "O checklist de conformidade aponta o identificador ausente, e só ele")]
    public void Conformidade_SemIdentificador_ApontaOItem()
    {
        ProcessoSeletivo processo = ProcessoConformeFactory.Criar();
        ConfiguracaoDeclarada semIdentificador = ConfiguracaoLidaBuilder.Do(processo).SemIdentificador().Montar();

        IReadOnlyList<ItemConformidade> itens = ChecklistDeConformidade.AvaliarConformidade(semIdentificador, CadastrosDeTeste.Para(processo));

        itens.Where(static i => !i.Ok).Select(static i => i.Codigo)
            .Should().Equal("identificador_legivel_nao_declarado");
        itens.Single(static i => i.Codigo == "identificador_legivel_nao_declarado").Dimensao
            .Should().Be(DimensaoConformidade.Identificacao);
    }

    [Fact(DisplayName = "A declaração tirada antes da troca do identificador continua com o identificador antigo")]
    public void Troca_NaoAlteraADeclaracaoJaTirada()
    {
        ProcessoSeletivo processo = ProcessoConformeFactory.Criar();
        IdentificadorLegivel original = processo.Identidade.Conferida().IdentificadorLegivel;
        IdentidadeDoProcessoDeclarada tiradaAntes = processo.Declaracao().Identidade;

        processo.DefinirIdentificadorLegivel(Identificador("psiq-2026")).IsSuccess.Should().BeTrue();

        tiradaAntes.IdentificadorLegivel.Should().Be(original);
        processo.Identidade.IdentificadorLegivel.Should().Be(Identificador("psiq-2026"));
    }

    [Fact(DisplayName = "A troca do identificador conserva o resto da identidade, em instâncias novas do tipo e da unidade")]
    public void Troca_ConservaOResto()
    {
        ProcessoSeletivo processo = ProcessoConformeFactory.Criar();
        IdentidadeDoProcessoConferida antes = processo.Identidade.Conferida();

        processo.DefinirIdentificadorLegivel(Identificador("psiq-2026")).IsSuccess.Should().BeTrue();

        IdentidadeDoProcessoConferida depois = processo.Identidade.Conferida();
        (depois.Nome, depois.OrigemCandidatos, depois.TipoProcesso, depois.UnidadeAdministradora)
            .Should().Be((antes.Nome, antes.OrigemCandidatos, antes.TipoProcesso, antes.UnidadeAdministradora));
        depois.TipoProcesso.Should().NotBeSameAs(antes.TipoProcesso);
        depois.UnidadeAdministradora.Should().NotBeSameAs(antes.UnidadeAdministradora);
    }

    [Fact(DisplayName = "Processo publicado recusa a troca do identificador pela guarda de edição")]
    public void Publicado_Recusa()
    {
        ProcessoSeletivo processo = ProcessoConformeFactory.Criar();
        IdentificadorLegivel original = processo.Identidade.IdentificadorLegivel!.Value;
        Publicar(processo).IsSuccess.Should().BeTrue();

        processo.DefinirIdentificadorLegivel(Identificador("psiq-2026"))
            .Error!.Code.Should().Be("ProcessoSeletivo.MutacaoPosPublicacaoBloqueada");
        processo.Identidade.IdentificadorLegivel.Should().Be(original);
    }

    private static IdentificadorLegivel Identificador(string valor) => IdentificadorLegivel.Criar(valor).Value;

    private static Result<VersaoConfiguracao> Publicar(ProcessoSeletivo processo) => processo.Publicar(
        new CenarioDeCongelamento { Dados = ProcessoConformeFactory.Dados(), Documento = new DocumentoCongelado(BytesCanonicos, "1.1", "canonical-json/sha256@v1", HashFixo), AtorUsuarioContaId = "user-conta-1", Relogio = new RelogioFixo(Agora) });

    private sealed class RelogioFixo(DateTimeOffset instante) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => instante;
    }
}
