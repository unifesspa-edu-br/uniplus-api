namespace Unifesspa.UniPlus.Selecao.Application.DTOs;

/// <summary>As análises com bancas do processo inteiro, só das unidades em que quem consulta tem a permissão.</summary>
/// <param name="Analises">Na ordem do edital: em cada fase, as análises dela e, em seguida, as das etapas.</param>
public sealed record AnalisesComBancasDoProcessoDto(IReadOnlyList<AnaliseComBancasDoProcessoDto> Analises);

/// <summary>Uma análise que o edital declara e as bancas que a fazem.</summary>
/// <param name="Fase">A fase em que a análise acontece.</param>
/// <param name="Etapa">A etapa em que a análise acontece; nula quando ela acontece na própria fase.</param>
/// <param name="Unidade">A unidade que cuida das bancas da análise: a que a etapa declara ou, sem ela, a da fase.</param>
/// <param name="BancaDeclaradaId">A primeira banca que o edital declara para a análise, que a identifica nas demais rotas.</param>
/// <param name="Rotulo">O nome do tipo de banca como o edital o publicou.</param>
/// <param name="Categorias">Os códigos das categorias de documento que as bancas atendem; vazia quando atendem todos.</param>
/// <param name="Modalidades">Os códigos das modalidades que as bancas atendem; vazia quando o edital não as declara.</param>
/// <param name="Bancas">As bancas da análise, na ordem do edital.</param>
public sealed record AnaliseComBancasDoProcessoDto(
    FaseDasBancasDto Fase,
    EtapaDasBancasDto? Etapa,
    UnidadeQueCuidaDasBancasDto Unidade,
    Guid BancaDeclaradaId,
    string Rotulo,
    IReadOnlyList<string> Categorias,
    IReadOnlyList<string> Modalidades,
    IReadOnlyList<BancaDaAnaliseNoProcessoDto> Bancas);

/// <summary>A fase de uma análise, como o edital a publicou.</summary>
/// <param name="Id">O identificador da fase na versão vigente; pode mudar em outra versão.</param>
/// <param name="Codigo">O código do tipo da fase.</param>
/// <param name="Nome">O nome da fase.</param>
/// <param name="OrganizadaEmChamadas">Se a fase se repete em chamadas.</param>
public sealed record FaseDasBancasDto(Guid Id, string Codigo, string Nome, bool OrganizadaEmChamadas);

/// <summary>A etapa de uma análise, como o edital a publicou.</summary>
/// <param name="Id">O identificador da etapa.</param>
/// <param name="Nome">O nome da etapa.</param>
public sealed record EtapaDasBancasDto(Guid Id, string Nome);

/// <summary>A unidade que cuida das bancas de uma análise, como o edital a publicou.</summary>
/// <param name="Sigla">A sigla da unidade.</param>
/// <param name="Nome">O nome da unidade.</param>
public sealed record UnidadeQueCuidaDasBancasDto(string Sigla, string Nome);

/// <summary>Uma banca da análise.</summary>
/// <param name="BancaId">A banca que o edital declara ou que a unidade cadastrou.</param>
/// <param name="Numero">A posição da banca entre as da mesma análise, a partir de 1.</param>
public sealed record BancaDaAnaliseNoProcessoDto(Guid BancaId, int Numero);
