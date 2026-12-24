namespace Unifesspa.UniPlus.Selecao.Domain.Interfaces;

using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Guarda o que a unidade mantém das bancas sem retificar o edital, e as bancas que ela cadastra.</summary>
public interface ICadastroDaBancaRepository
{
    /// <summary>
    /// O cadastro da banca com os períodos de trabalho, rastreado para mudança. É nulo na banca do edital em que a unidade ainda não
    /// mudou nada. O registro das mudanças anteriores não vem junto.
    /// </summary>
    Task<CadastroDaBanca?> ObterAsync(Guid processoId, Guid bancaId, CancellationToken cancellationToken);

    /// <summary>
    /// A revisão do cadastro rastreado, como foi lido ou gravado por último: depois de gravar uma mudança, é a revisão nova.
    /// </summary>
    RevisaoDoRegistro ObterRevisao(CadastroDaBanca cadastro);

    /// <summary>A banca, sem rastreamento; nula quando o processo não a tem ou o edital a retirou.</summary>
    Task<IdentidadeDaBanca?> ObterBancaAsync(Guid processoId, Guid bancaId, CancellationToken cancellationToken);

    /// <summary>Os cadastros das bancas informadas, com os períodos e sem rastreamento; a banca sem cadastro fica fora do resultado.</summary>
    Task<IReadOnlyDictionary<Guid, CadastroNaRevisao>> ListarParaLeituraAsync(
        Guid processoId, IReadOnlyCollection<Guid> bancas, CancellationToken cancellationToken);

    /// <summary>Das bancas informadas, as que a unidade encerrou, lidas do banco a cada chamada.</summary>
    Task<IReadOnlySet<Guid>> ListarEncerradasAsync(Guid processoId, IReadOnlyCollection<Guid> bancas, CancellationToken cancellationToken);

    /// <summary>Acrescenta à transação atual o cadastro de uma banca que já existe.</summary>
    void Adicionar(CadastroDaBanca cadastro);

    /// <summary>Acrescenta à transação atual a banca que a unidade cadastrou e o cadastro dela.</summary>
    void Adicionar(IdentidadeDaBanca banca, CadastroDaBanca cadastro);
}
