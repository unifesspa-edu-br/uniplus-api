namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Edicao;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ProvaPresencial;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Publicacao;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// As operações que não passam pela guarda de edição: o congelamento as chama sobre um processo
/// publicado, e a remoção do formulário tem a guarda própria do rascunho.
/// </summary>
public sealed class OperacoesComProtocoloProprioTests
{
    private static readonly Dictionary<string, CopiaDoItemNoCatalogo> CatalogoVazio = [];

    [Fact(DisplayName = "Recopiar ao congelar funciona no processo publicado e exige a proteção vigente")]
    public void RecopiarAoCongelar_SemGuarda()
    {
        ProcessoSeletivo processo = ProcessoEmEdicaoDeTeste.Publicado(out _);

        Result resultado = processo.RecopiarAoCongelar(Copias(ProtecaoVazia()));
        Action semProtecao = () => processo.RecopiarAoCongelar(Copias(null!));

        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        semProtecao.Should().Throw<ArgumentNullException>();
    }

    [Fact(DisplayName = "Remover formulário em processo publicado recusa pela guarda de edição")]
    public void RemoverFormulario_PublicadoRecusaPelaGuarda()
    {
        ProcessoSeletivo processo = ProcessoEmEdicaoDeTeste.Publicado(out _);

        Result resultado = processo.RemoverFormulario(PapelDoFormularioDeTeste.Inscricao);

        resultado.Error!.Code.Should().Be("ProcessoSeletivo.MutacaoPosPublicacaoBloqueada");
    }

    private static CopiasDoCongelamento Copias(ProtecaoVigenteDasExigencias protecao) =>
        new(CatalogoVazio, new HashSet<string>(), new Dictionary<Guid, UnidadeResponsavelSnapshot>(), protecao, MunicipiosConferidosNoGeo.Nenhum, new Dictionary<Guid, PadraoDeArquivoDoTipo>());

    private static ProtecaoVigenteDasExigencias ProtecaoVazia() => new(
        new Dictionary<string, ClassificacaoDeProtecao>(), new Dictionary<Guid, ProtecaoDoDocumento>(), new HashSet<string>(), new HashSet<Guid>());
}
